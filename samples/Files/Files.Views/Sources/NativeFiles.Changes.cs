// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Files.Model;
using Microsoft.Win32.SafeHandles;

namespace Files.Sources;

/// <summary>The steps that change files, where those of .NET would replace something, follow a link or lose what the system keeps of a file.</summary>
internal static unsafe partial class NativeFiles
{
    private const int IsThere = 17;
    private const int OtherDisk = 18;
    private const int NotKnown = 22;

    private const uint OnlyUser = 0b111_000_000;
    private const UnixFileMode AllRights = (UnixFileMode)0b111_111_111;

    // These have other numbers on each system. The first one is AT_FDCWD.
    private static readonly int s_thisFolder = OperatingSystem.IsMacOS() ? -2 : -100;
    private static readonly int s_hasNoSuchCall = OperatingSystem.IsMacOS() ? 78 : 38;
    private static readonly int s_isNotEmpty = OperatingSystem.IsMacOS() ? 66 : 39;
    private static readonly int s_isTooLong = OperatingSystem.IsMacOS() ? 63 : 36;
    private static readonly int s_isNoText = OperatingSystem.IsMacOS() ? 92 : 84;
    private static readonly int s_isNotSupported = OperatingSystem.IsMacOS() ? 45 : 95;

    /// <summary>Gets the numbers of a folder and of all around it.</summary>
    public static IReadOnlyList<FileNumber> GetNumbersAround(string folder)
    {
        var numbers = new List<FileNumber>();
        if (OperatingSystem.IsWindows())
        {
            for (var path = GetRealPath(folder); path is not null; path = Path.GetDirectoryName(path))
            {
                numbers.Add(LookOnWindows(path)?.Number ?? throw Missing(folder));
            }

            return numbers;
        }

        // The system goes up from where the folder really is, and in the topmost one it stays there.
        var next = folder + "/.";
        while (Look(next)?.Number is { } number)
        {
            if (numbers.Count > 0 && numbers[^1] == number)
            {
                return numbers;
            }

            numbers.Add(number);
            next = numbers.Count == 1 ? folder + "/.." : next + "/..";
        }

        throw Missing(folder);
    }

    public static void CreateFolder(string path, bool isPrivate)
    {
        if (OperatingSystem.IsWindows())
        {
            CheckForWindows(path);
            ThrowOnWindows(CreateDirectoryW(GetLongPath(path), 0) != 0, path);
        }
        else
        {
            const uint Usual = 0b111_111_111;
            Throw(mkdir(path, isPrivate ? OnlyUser : Usual), path);
        }
    }

    /// <summary>Gives something another name, and never replaces anything.</summary>
    public static void Rename(string from, string to)
    {
        if (OperatingSystem.IsWindows())
        {
            // Without a flag it neither replaces something nor copies to another disk.
            CheckForWindows(to);
            ThrowOnWindows(MoveFileExW(GetLongPath(from), GetLongPath(to), 0) != 0, to);
            return;
        }

        int result;
        try
        {
            const uint NeverReplaces = 1;
            const uint NeverReplacesOnMac = 4;
            result = OperatingSystem.IsMacOS() ? renamex_np(from, to, NeverReplacesOnMac) : renameat2(s_thisFolder, from, s_thisFolder, to, NeverReplaces);
            if (result == 0)
            {
                return;
            }

            var error = Marshal.GetLastPInvokeError();
            if (error != s_isNotSupported && error != NotKnown && error != s_hasNoSuchCall)
            {
                throw CreateChangeError(error, to);
            }
        }
        catch (EntryPointNotFoundException)
        {
            // An older library of C.
        }

        RenameInSteps(from, to, canLink: true);
    }

    /// <summary>Renames where the system cannot refuse a name that is taken, as on some disks of the network. Something of ours takes the new name first, which only one program can do.</summary>
    /// <param name="from">The path.</param>
    /// <param name="to">The new path.</param>
    /// <param name="canLink">Whether to try a second name for the file, which not each disk has.</param>
    /// <param name="linked">For a test: called while the file has both names.</param>
    internal static void RenameInSteps(string from, string to, bool canLink, Action? linked = null)
    {
        if (Look(from) is not { } stamp)
        {
            throw new FileNotFoundException($"{Path.GetFileName(from)} is not there any more.");
        }

        if (Look(to) is not null)
        {
            throw CreateTaken(Path.GetFileName(to));
        }

        if (stamp.Kind == FileKind.Folder)
        {
            // The system puts a folder only in the place of an empty one.
            Throw(mkdir(to, OnlyUser), to);
            if (rename(from, to) != 0)
            {
                var error = Marshal.GetLastPInvokeError();
                _ = rmdir(to);
                throw CreateChangeError(error == s_isNotEmpty ? IsThere : error, to);
            }

            return;
        }

        if (canLink)
        {
            if (linkat(s_thisFolder, from, s_thisFolder, to, 0) == 0)
            {
                linked?.Invoke();

                // Another program can have put something else at one of the two names, and that stays.
                if (Look(from) is { } last && last.IsSameItem(stamp) && unlink(from) != 0)
                {
                    var error = Marshal.GetLastPInvokeError();
                    if (Look(to) is { } second && second.IsSameItem(stamp))
                    {
                        _ = unlink(to);
                    }

                    throw CreateChangeError(error, from);
                }

                return;
            }

            if (Marshal.GetLastPInvokeError() is IsThere)
            {
                throw CreateTaken(Path.GetFileName(to));
            }
        }

        FileNumber? number;
        try
        {
            using var file = File.OpenHandle(to, FileMode.CreateNew, FileAccess.Write);
            number = Look(to)?.Number;
        }
        catch (IOException) when (Look(to) is not null)
        {
            throw CreateTaken(Path.GetFileName(to));
        }

        // Another program can have written into it since.
        if (Look(to) is not { Size: 0 } ours || ours.Number != number)
        {
            throw CreateTaken(Path.GetFileName(to));
        }

        if (rename(from, to) != 0)
        {
            var error = Marshal.GetLastPInvokeError();
            if (Look(to) is { Size: 0 } left && left.Number == number)
            {
                _ = unlink(to);
            }

            throw CreateChangeError(error, to);
        }
    }

    /// <summary>Copies a file, and never replaces anything.</summary>
    public static void CopyFile(string from, string to, Action<FileNumber> made, Action<long> report, CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsMacOS())
        {
            CopyOnMac(from, to, made, report, cancellationToken);
        }
        else if (OperatingSystem.IsWindows())
        {
            CopyOnWindows(from, to, made, report, cancellationToken);
        }
        else if (OperatingSystem.IsLinux())
        {
            CopyOnLinux(from, to, made, report, cancellationToken);
        }
    }

    public static void CopyLink(string from, string to)
    {
        if (OperatingSystem.IsWindows())
        {
            // Windows has two kinds of links, and a link to a folder is one also when it leads to nothing.
            const int IsFolderLink = 1;
            const int WithoutRights = 2;
            var isFolder = (File.GetAttributes(GetLongPath(from)) & FileAttributes.Directory) != 0;
            CheckForWindows(to);
            ThrowOnWindows(CreateSymbolicLinkW(GetLongPath(to), GetTarget(isFolder ? new DirectoryInfo(GetLongPath(from)) : new FileInfo(GetLongPath(from))), (isFolder ? IsFolderLink : 0) | WithoutRights) != 0, to);
        }
        else
        {
            Throw(symlink(GetTarget(new FileInfo(from)), to), to);
        }

        static string GetTarget(FileSystemInfo link) => link.LinkTarget ?? throw new FileException($"This is no link any more: {link.Name}");
    }

    /// <summary>Gives a copied folder the date and the rights. A disk that does not know them, such as many sticks, keeps its own.</summary>
    public static void FinishFolder(string from, string to)
    {
        try
        {
            if (OperatingSystem.IsMacOS())
            {
                Throw(copyfile(from, to, 0, CopiesRights | CopiesStat | CopiesAttributes | FollowsNoSource), to);
                Unlock(to);
            }
            else if (OperatingSystem.IsLinux())
            {
                SetRights(from, to);
                Directory.SetLastWriteTimeUtc(to, Directory.GetLastWriteTimeUtc(from));
            }
            else if (OperatingSystem.IsWindows())
            {
                var (source, target) = (new DirectoryInfo(GetLongPath(from)), new DirectoryInfo(GetLongPath(to)));
                const FileAttributes Kept = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReadOnly | FileAttributes.Archive;
                target.Attributes = (source.Attributes & Kept) | FileAttributes.Directory;
                target.CreationTimeUtc = source.CreationTimeUtc;
                target.LastWriteTimeUtc = source.LastWriteTimeUtc;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static void MakeWritable(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            // There the mark of a folder does not stop anybody.
            return;
        }

        try
        {
            File.SetUnixFileMode(path, File.GetUnixFileMode(path) | (UnixFileMode)OnlyUser);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    [UnsupportedOSPlatform("windows")]
    private static void SetRights(string from, string to)
    {
        try
        {
            File.SetUnixFileMode(to, File.GetUnixFileMode(from) & AllRights);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Disks without rights refuse them, and the content is what counts.
        }
    }

    public static void Flush(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            // Windows flushes only what somebody may write.
            var name = GetLongPath(path);
            var attributes = File.GetAttributes(name);
            var isReadOnly = (attributes & FileAttributes.ReadOnly) != 0;
            if (isReadOnly)
            {
                File.SetAttributes(name, attributes & ~FileAttributes.ReadOnly);
            }

            try
            {
                using var handle = File.OpenHandle(name, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
                RandomAccess.FlushToDisk(handle);
            }
            finally
            {
                if (isReadOnly)
                {
                    File.SetAttributes(name, attributes);
                }
            }
        }
        else
        {
            using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            RandomAccess.FlushToDisk(handle);
        }
    }

    /// <summary>Deletes one name. A folder goes only when it is empty, and a link goes itself.</summary>
    public static void Delete(string path, FileKind kind)
    {
        if (!OperatingSystem.IsWindows())
        {
            // The system itself says which of the two it is: neither of them takes the other kind.
            Throw(kind == FileKind.Folder ? rmdir(path) : unlink(path), path);
            return;
        }

        var name = GetLongPath(path);
        var attributes = File.GetAttributes(name);
        var isFolder = (attributes & FileAttributes.Directory) != 0;
        if ((ComputerFiles.GetKind(attributes, isFolder) == FileKind.Folder) != (kind == FileKind.Folder))
        {
            throw new FileException($"{Path.GetFileName(path)} is something else now.");
        }

        if ((attributes & FileAttributes.ReadOnly) != 0)
        {
            File.SetAttributes(name, attributes & ~FileAttributes.ReadOnly);
        }

        // It removes a link to a folder itself, and a folder only when it is empty.
        var isGone = (isFolder ? RemoveDirectoryW(name) : DeleteFileW(name)) != 0;
        var error = Marshal.GetLastPInvokeError();
        if (!isGone && (attributes & FileAttributes.ReadOnly) != 0)
        {
            File.SetAttributes(name, attributes);
        }

        Marshal.SetLastPInvokeError(error);
        ThrowOnWindows(isGone, path);
    }

    private static DirectoryNotFoundException Missing(string folder) => new($"The folder is not there any more: {Path.GetFileName(folder)}");

    private static void Throw(int result, string path)
    {
        if (result != 0)
        {
            throw CreateChangeError(Marshal.GetLastPInvokeError(), path);
        }
    }

    [SupportedOSPlatform("windows")]
    private static void ThrowOnWindows(bool isDone, string path)
    {
        if (isDone)
        {
            return;
        }

        const int FileIsThere = 80;
        const int NameIsThere = 183;
        const int AnotherDisk = 17;
        const int InvalidName = 123;
        const int NotEmpty = 145;
        var error = Marshal.GetLastPInvokeError();
        var name = Path.GetFileName(path);
        throw error switch
        {
            FileIsThere or NameIsThere => CreateTaken(name),
            AnotherDisk => new FileException(FileError.OtherDisk, $"{name} is on another disk."),
            InvalidName => CreateNotAllowed(name),
            NotEmpty => new FileException(FileError.NotEmpty, $"{name} is not empty."),
            _ => CreateError(error, path),
        };
    }

    /// <summary>Makes the exception for an error of a step that changes something.</summary>
    private static Exception CreateChangeError(int error, string path)
    {
        var name = Path.GetFileName(path);
        return error == IsThere ? CreateTaken(name)
            : error == s_isNotEmpty ? new FileException(FileError.NotEmpty, $"{name} is not empty.")
            : error == OtherDisk ? new FileException(FileError.OtherDisk, $"{name} is on another disk.")
            : error == s_isTooLong || error == s_isNoText || (error == NotKnown && !FileNames.IsForWindows(name)) ? CreateNotAllowed(name)
            : CreateError(error, path);
    }

    private static FileException CreateTaken(string name) => new(FileError.NameTaken, $"{name} is there already.");

    private static FileException CreateNotAllowed(string name) => new(FileError.NameNotAllowed, $"This disk does not allow the name {name}.");

    [SupportedOSPlatform("windows")]
    private static void CheckForWindows(string path)
    {
        if (Path.GetFileName(path) is var name && !FileNames.IsForWindows(name))
        {
            throw CreateNotAllowed(name);
        }
    }

    // Flags of copyfile.
    private const uint CopiesRights = 1 << 0;
    private const uint CopiesStat = 1 << 1;
    private const uint CopiesAttributes = 1 << 2;
    private const uint FollowsNoSource = 1 << 18;

    [SupportedOSPlatform("macos")]
    private static void CopyOnMac(string from, string to, Action<FileNumber> made, Action<long> report, CancellationToken cancellationToken)
    {
        // The system copies by itself only a note where the content is, when the disk can do this. Otherwise it copies all. Neither replaces something.
        const uint Clones = 1 << 24;
        const uint GetsTarget = 3;
        const uint SetsCallback = 6;
        const uint SetsContext = 7;
        var state = copyfile_state_alloc();
        var progress = GCHandle.Alloc((report, cancellationToken));
        try
        {
            delegate* unmanaged[Cdecl]<int, int, nint, byte*, byte*, nint, int> callback = &OnCopied;
            if (copyfile_state_set(state, SetsCallback, (nint)callback) == 0)
            {
                _ = copyfile_state_set(state, SetsContext, GCHandle.ToIntPtr(progress));
            }

            var result = copyfile(from, to, state, Clones);
            var error = Marshal.GetLastPInvokeError();

            // The system keeps the copy open until the end of this. A note of where the content is was never open.
            var target = -1;
            if ((copyfile_state_get(state, GetsTarget, &target) == 0 && target >= 0 ? LookOnMac(target) : result == 0 ? Look(to)?.Number : null) is { } number)
            {
                made(number);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (result != 0)
            {
                throw CreateChangeError(error, to);
            }
        }
        finally
        {
            progress.Free();
            _ = copyfile_state_free(state);
        }

        Unlock(to);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnCopied(int what, int stage, nint state, byte* from, byte* to, nint context)
    {
        const int Data = 4;
        const int Progress = 4;
        const uint CopiedBytes = 8;
        const int GoesOn = 0;
        const int Quits = 2;
        try
        {
            var (report, token) = ((Action<long>, CancellationToken))GCHandle.FromIntPtr(context).Target!;
            if (token.IsCancellationRequested)
            {
                return Quits;
            }

            long count;
            if (what == Data && stage == Progress && copyfile_state_get(state, CopiedBytes, &count) == 0)
            {
                report(count);
            }

            return GoesOn;
        }
        catch (Exception)
        {
            // Nothing may go through the code of the system. The copy ends with an error then.
            return Quits;
        }
    }

    /// <summary>The copy of a file that is locked is locked too, and could not get its name.</summary>
    [SupportedOSPlatform("macos")]
    private static void Unlock(string path)
    {
        const uint Locked = 0x2 | 0x4;
        MacStat stat;
        if ((RuntimeInformation.ProcessArchitecture == Architecture.X64 ? lstat64(path, &stat) : lstat(path, &stat)) == 0 && (stat.Flags & Locked) != 0)
        {
            Throw(lchflags(path, stat.Flags & ~Locked), path);
        }
    }

    [SupportedOSPlatform("linux")]
    private static void CopyOnLinux(string from, string to, Action<FileNumber> made, Action<long> report, CancellationToken cancellationToken)
    {
        const int PartSize = 1 << 20;
        using var source = File.OpenHandle(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, FileOptions.SequentialScan);

        // Nobody else can read it before it has the rights of the other one. It fails when something is there.
        FileStream stream;
        try
        {
            stream = new FileStream(to, new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, BufferSize = 0, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite });
        }
        catch (IOException exception) when (exception is PathTooLongException || exception.HResult == s_isNoText || (exception.HResult == NotKnown && !FileNames.IsForWindows(Path.GetFileName(to))))
        {
            throw CreateNotAllowed(Path.GetFileName(to));
        }
        catch (IOException) when (Look(to) is not null)
        {
            throw CreateTaken(Path.GetFileName(to));
        }

        report(0);
        using (stream)
        {
            var target = stream.SafeFileHandle;
            var part = ArrayPool<byte>.Shared.Rent(PartSize);
            try
            {
                for (var done = 0L; ;)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var length = RandomAccess.Read(source, part, done);
                    if (length == 0)
                    {
                        break;
                    }

                    RandomAccess.Write(target, part.AsSpan(0, length), done);
                    done += length;
                    report(done);
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(part);
                if (LookOnLinux(target) is { } number)
                {
                    made(number);
                }
            }

            SetRights(from, to);
            File.SetLastWriteTimeUtc(target, File.GetLastWriteTimeUtc(source));
        }
    }

    [SupportedOSPlatform("windows")]
    private static void CopyOnWindows(string from, string to, Action<FileNumber> made, Action<long> report, CancellationToken cancellationToken)
    {
        const uint FailsIfThere = 1;
        const uint CopiesLinkItself = 0x800;
        CheckForWindows(to);
        var progress = GCHandle.Alloc((made, report, cancellationToken));
        try
        {
            var isDone = CopyFileExW(GetLongPath(from), GetLongPath(to), &OnCopiedOnWindows, GCHandle.ToIntPtr(progress), null, FailsIfThere | CopiesLinkItself) != 0;
            var error = Marshal.GetLastPInvokeError();
            cancellationToken.ThrowIfCancellationRequested();
            Marshal.SetLastPInvokeError(error);
            ThrowOnWindows(isDone, to);
        }
        finally
        {
            progress.Free();
        }
    }

    [SupportedOSPlatform("windows")]
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint OnCopiedOnWindows(long size, long copied, long streamSize, long streamCopied, uint stream, uint reason, nint source, nint target, nint context)
    {
        const uint GoesOn = 0;
        const uint Cancels = 1;
        try
        {
            var (made, report, token) = ((Action<FileNumber>, Action<long>, CancellationToken))GCHandle.FromIntPtr(context).Target!;
            using var handle = new SafeFileHandle(target, ownsHandle: false);
            if (GetNumberOnWindows(handle) is { } number)
            {
                made(number);
            }

            report(copied);
            return token.IsCancellationRequested ? Cancels : GoesOn;
        }
        catch (Exception)
        {
            return Cancels;
        }
    }

    /// <summary>Gets where a folder really is, without the links on the way.</summary>
    [SupportedOSPlatform("windows")]
    private static string GetRealPath(string folder)
    {
        const uint ReadsMarks = 0x80;
        const uint OpensFolders = 0x02000000;
        using var handle = CreateFileW(GetLongPath(folder), ReadsMarks, FileShare.ReadWrite | FileShare.Delete, 0, FileMode.Open, OpensFolders, 0);
        if (handle.IsInvalid)
        {
            throw CreateError(Marshal.GetLastPInvokeError(), folder);
        }

        var length = GetFinalPathNameByHandleW(handle, null, 0, 0);
        var buffer = new char[length + 1];
        fixed (char* text = buffer)
        {
            length = GetFinalPathNameByHandleW(handle, text, (uint)buffer.Length, 0);
        }

        return length > 0 && length < buffer.Length ? new string(buffer, 0, (int)length) : throw CreateError(Marshal.GetLastPInvokeError(), folder);
    }

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int mkdir(string path, uint mode);

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int rmdir(string path);

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int unlink(string path);

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int symlink(string target, string path);

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int rename(string from, string to);

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int linkat(int fromFolder, string from, int toFolder, string to, int flags);

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int renamex_np(string from, string to, uint flags);

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int renameat2(int fromFolder, string from, int toFolder, string to, uint flags);

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int lchflags(string path, uint flags);

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int copyfile(string from, string to, nint state, uint flags);

    [LibraryImport("libc")]
    private static partial nint copyfile_state_alloc();

    [LibraryImport("libc")]
    private static partial int copyfile_state_free(nint state);

    [LibraryImport("libc")]
    private static partial int copyfile_state_set(nint state, uint flag, nint value);

    [LibraryImport("libc")]
    private static partial int copyfile_state_get(nint state, uint flag, void* value);

    [LibraryImport("kernel32", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CreateDirectoryW(string path, nint security);

    [LibraryImport("kernel32", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RemoveDirectoryW(string path);

    [LibraryImport("kernel32", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial int DeleteFileW(string path);

    [LibraryImport("kernel32", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MoveFileExW(string from, string to, uint flags);

    [LibraryImport("kernel32", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial byte CreateSymbolicLinkW(string path, string target, int flags);

    [LibraryImport("kernel32", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CopyFileExW(string from, string to, delegate* unmanaged[Stdcall]<long, long, long, long, uint, uint, nint, nint, nint, uint> progress, nint context, int* cancels, uint flags);

    [LibraryImport("kernel32", SetLastError = true)]
    private static partial uint GetFinalPathNameByHandleW(SafeFileHandle file, char* path, uint length, uint flags);
}
