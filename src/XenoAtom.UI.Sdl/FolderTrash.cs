// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace XenoAtom.UI.Sdl;

/// <summary>The trash of desktops with Linux, by the rules of freedesktop.org: folders with the files, and a small text for each that says where it was.</summary>
/// <remarks>
/// A file is only ever renamed, so it is never in two places or in none. A rename does not go to another disk, so a disk without a trash of its own keeps the file.
/// <see href="https://specifications.freedesktop.org/trash-spec/latest/">The rules</see>.
/// </remarks>
[UnsupportedOSPlatform("windows")]
internal sealed partial class FolderTrash
{
    private const UnixFileMode OnlyUser = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private const int OtherDisk = 18;
    private const int IsThereAlready = 17;
    private const int NotKnown = 22;
    private const int NoSuchCall = 38;

    // AT_FDCWD and RENAME_NOREPLACE of Linux.
    private const int ThisFolder = -100;
    private const uint KeepsWhatIsThere = 1;

    // A name has 255 bytes at most, and that of the text is longer than that of the file.
    private const int LongestName = 200;

    /// <summary>Gets the trash of the home folder.</summary>
    public string Home { get; init; } = Path.Combine(GetDataFolder(), "Trash");

    /// <summary>Gets what finds the top folder of the disk with a folder.</summary>
    public Func<string, string?> FindDisk { get; init; } = static folder => FindMount(File.ReadLines("/proc/self/mountinfo"), folder);

    /// <summary>Moves a file or a folder. A link goes itself, and not what it shows to.</summary>
    /// <param name="path">The full path.</param>
    /// <returns>Where it is in the trash.</returns>
    /// <exception cref="IOException">It cannot be moved.</exception>
    /// <exception cref="UnauthorizedAccessException">The user may not move it.</exception>
    public string Move(string path)
    {
        if (Path.GetDirectoryName(path) is not { } parent)
        {
            throw new IOException($"{path} is a whole disk.");
        }

        var folder = GetRealPath(parent);
        path = Path.Combine(folder, Path.GetFileName(path));
        if (!IsThere(path))
        {
            throw new FileNotFoundException($"{path} is not there.", path);
        }

        CreateFolder(Home);
        if (IsIn(path, GetRealPath(Home)))
        {
            throw new IOException($"{path} is in the trash already.");
        }

        if (TryMove(path, Home, path) is { } place)
        {
            return place;
        }

        if (FindDisk(folder) is not { } disk || FindTrash(disk) is not { } trash)
        {
            throw new IOException($"The disk with {path} has no trash.");
        }

        if (IsIn(path, trash))
        {
            throw new IOException($"{path} is in the trash already.");
        }

        // The disk can have another place later, so the text has the way from its top folder.
        return TryMove(path, trash, Path.GetRelativePath(disk, path)) ?? throw new IOException($"The disk with {path} has no trash.");
    }

    /// <summary>Moves something from a trash to where it was, and takes away its text there.</summary>
    /// <param name="place">The path that <see cref="Move"/> has given back.</param>
    /// <param name="path">Where it was.</param>
    /// <exception cref="IOException">It is not in the trash any more, or something is there.</exception>
    public static void Restore(string place, string path)
    {
        if (Rename(place, path) is not 0 and var error)
        {
            throw new IOException($"{Path.GetFileName(path)} cannot come back from the trash: {Marshal.GetPInvokeErrorMessage(error)}");
        }

        // The file is back, so a text that stays does no harm: a desktop shows nothing for it.
        if (Path.GetDirectoryName(Path.GetDirectoryName(place)) is { } trash)
        {
            try
            {
                File.Delete(Path.Combine(trash, "info", Path.GetFileName(place) + ".trashinfo"));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    /// <summary>Finds the top folder of the disk with a folder, in the list of the system.</summary>
    internal static string? FindMount(IEnumerable<string> lines, string folder)
    {
        string? found = null;
        foreach (var line in lines)
        {
            // The fifth word is the place. A space in it is written as \040.
            var words = line.Split(' ');
            if (words.Length > 4 && Unescape(words[4]) is var place && (place == folder || IsIn(folder, place)) && place.Length >= (found?.Length ?? 0))
            {
                found = place;
            }
        }

        return found;
    }

    private static string GetDataFolder()
        => Environment.GetEnvironmentVariable("XDG_DATA_HOME") is { } folder && Path.IsPathFullyQualified(folder)
            ? folder
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile, Environment.SpecialFolderOption.DoNotVerify), ".local", "share");

    /// <summary>Finds the trash of the user on another disk, and creates it when there is none.</summary>
    private static string? FindTrash(string disk)
    {
        // An administrator can make one folder for all users. It counts only when no user can take away what belongs to another one.
        var user = getuid().ToString(CultureInfo.InvariantCulture);
        var shared = new DirectoryInfo(Path.Combine(disk, ".Trash"));
        if (shared is { Exists: true, LinkTarget: null } && (shared.UnixFileMode & UnixFileMode.StickyBit) != 0 && TryCreateOwn(Path.Combine(shared.FullName, user)) is { } own)
        {
            return own;
        }

        return TryCreateOwn(Path.Combine(disk, $".Trash-{user}"));
    }

    private static string? TryCreateOwn(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder, OnlyUser);
            if (new DirectoryInfo(folder).LinkTarget is not null)
            {
                return null;
            }

            // Only the owner can do this. So the folder is none that another user has put there to get the files.
            File.SetUnixFileMode(folder, OnlyUser);
            return folder;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Moves a file into a trash.</summary>
    /// <returns>Where it is, or <see langword="null"/> when the trash is on another disk. Then nothing has changed.</returns>
    private static string? TryMove(string path, string trash, string origin)
    {
        var (files, texts) = (Path.Combine(trash, "files"), Path.Combine(trash, "info"));
        CreateFolder(files);
        CreateFolder(texts);
        var name = Path.GetFileName(path);
        var (start, ending) = (Shorten(Path.GetFileNameWithoutExtension(name), LongestName - 40), Shorten(Path.GetExtension(name), 40));
        for (var i = 1; ; i++)
        {
            // The text comes first, and only one program can create it. So the name belongs to this file.
            var next = i == 1 ? start + ending : string.Create(CultureInfo.InvariantCulture, $"{start}.{i}{ending}");
            var (file, text) = (Path.Combine(files, next), Path.Combine(texts, next + ".trashinfo"));
            if (IsThere(file) || !TryWrite(text, origin))
            {
                continue;
            }

            var error = Rename(path, file);
            if (error == 0)
            {
                return file;
            }

            File.Delete(text);
            if (error == IsThereAlready)
            {
                // Another program has put it there just now, without a text.
                continue;
            }

            return error == OtherDisk ? null : throw new IOException($"{path} cannot be moved into the trash: {Marshal.GetPInvokeErrorMessage(error)}");
        }
    }

    /// <summary>Renames a file, and never replaces another one.</summary>
    /// <returns>0, or the error of the system.</returns>
    internal static int Rename(string path, string file)
    {
        if (OperatingSystem.IsLinux())
        {
            try
            {
                if (renameat2(ThisFolder, path, ThisFolder, file, KeepsWhatIsThere) == 0)
                {
                    return 0;
                }

                if (Marshal.GetLastPInvokeError() is var error and not (NotKnown or NoSuchCall))
                {
                    return error;
                }
            }
            catch (EntryPointNotFoundException)
            {
                // An older C library.
            }
        }

        // Some file systems, such as NFS, cannot do both in one step.
        return IsThere(file) ? IsThereAlready : rename(path, file) == 0 ? 0 : Marshal.GetLastPInvokeError();
    }

    /// <summary>Writes where the file was.</summary>
    /// <returns><see langword="false"/> when there is such a text already.</returns>
    private static bool TryWrite(string text, string origin)
    {
        FileStream stream;
        try
        {
            stream = new FileStream(text, FileMode.CreateNew, FileAccess.Write);
        }
        catch (IOException) when (IsThere(text))
        {
            return false;
        }

        try
        {
            using (stream)
            {
                var place = string.Join('/', origin.Split('/').Select(Uri.EscapeDataString));
                stream.Write(Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"[Trash Info]\nPath={place}\nDeletionDate={DateTime.Now:yyyy-MM-ddTHH:mm:ss}\n")));
            }
        }
        catch
        {
            // The disk is full, and half a text helps nobody.
            File.Delete(text);
            throw;
        }

        return true;
    }

    /// <summary>Cuts a name to a number of bytes, and not in the middle of a letter.</summary>
    private static string Shorten(string text, int bytes)
    {
        var length = 0;
        var count = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            count += rune.Utf8SequenceLength;
            if (count > bytes)
            {
                return text[..length];
            }

            length += rune.Utf16SequenceLength;
        }

        return text;
    }

    private static void CreateFolder(string folder) => Directory.CreateDirectory(folder, OnlyUser);

    /// <summary>Gets whether there is something, also a link to nothing.</summary>
    private static bool IsThere(string path) => Path.Exists(path) || new FileInfo(path).LinkTarget is not null;

    private static bool IsIn(string path, string folder) => path.StartsWith(folder.EndsWith('/') ? folder : folder + "/", StringComparison.Ordinal);

    private static string GetRealPath(string path)
    {
        var real = realpath(path, 0);
        if (real == 0)
        {
            throw new DirectoryNotFoundException($"{path} is not there: {Marshal.GetLastPInvokeErrorMessage()}");
        }

        try
        {
            return Marshal.PtrToStringUTF8(real)!;
        }
        finally
        {
            free(real);
        }
    }

    private static string Unescape(string text)
    {
        if (!text.Contains('\\', StringComparison.Ordinal))
        {
            return text;
        }

        // The kernel writes these four letters with their number: space, tab, new line and \.
        return text.Replace("\\040", " ", StringComparison.Ordinal).Replace("\\011", "\t", StringComparison.Ordinal).Replace("\\012", "\n", StringComparison.Ordinal).Replace("\\134", "\\", StringComparison.Ordinal);
    }

    [LibraryImport("libc")]
    private static partial uint getuid();

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int rename(string from, string to);

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int renameat2(int fromFolder, string from, int toFolder, string to, uint flags);

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint realpath(string path, nint buffer);

    [LibraryImport("libc")]
    private static partial void free(nint memory);
}
