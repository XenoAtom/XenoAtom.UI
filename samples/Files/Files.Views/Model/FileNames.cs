// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace Files.Model;

/// <summary>Rules for the names of files.</summary>
internal static class FileNames
{
    private const string PartStart = ".files-";
    private const string PartEnd = ".part";

    // What a disk of Windows does not allow, on each system.
    private const string NotOnWindows = "<>:\"/\\|?*";

    /// <summary>Gets why nobody can write such a name, or <see langword="null"/>. The disk can still refuse it.</summary>
    public static string? Check(string name)
        => name.Length == 0 ? "Write a name."
            : name is "." or ".." ? "This name is one of the system."
            : name.Contains('/') || (OperatingSystem.IsWindows() && name.Contains('\\')) ? "A name has no / in it."
            : name.Contains('\0') ? "A name has no zero in it."
            : null;

    /// <summary>Gets whether a disk of Windows allows a name. Windows itself cuts some of the others without a word, and then nobody finds the file again.</summary>
    public static bool IsForWindows(string name) => GetPossible(name) == name;

    /// <summary>Gets a name that each disk allows and that says nearly the same.</summary>
    public static string GetPossible(string name)
    {
        var letters = name.ToCharArray();
        for (var i = 0; i < letters.Length; i++)
        {
            if (letters[i] < ' ' || NotOnWindows.Contains(letters[i]))
            {
                letters[i] = '_';
            }
        }

        // Windows does not see a dot or a space at the end.
        var possible = new string(letters).TrimEnd('.', ' ');
        var start = possible.Split('.')[0].TrimEnd().ToUpperInvariant();
        var isDevice = start is "CON" or "PRN" or "AUX" or "NUL" || (start.Length == 4 && start[..3] is "COM" or "LPT" && start[3] is >= '1' and <= '9');
        possible = possible.Length == 0 ? "_" : isDevice ? "_" + possible : possible;

        // Most disks allow 255 units, of UTF-8 or of UTF-16.
        var ending = Path.GetExtension(possible);
        ending = ending.Length > 32 ? "" : ending;
        var stem = possible[..^ending.Length];
        while (System.Text.Encoding.UTF8.GetByteCount(stem) + System.Text.Encoding.UTF8.GetByteCount(ending) > 255)
        {
            stem = stem[..^(stem.Length > 1 && char.IsLowSurrogate(stem[^1]) ? 2 : 1)];
        }

        return stem + ending;
    }

    /// <summary>Gets the name for a second file with the same one: <c>letter 2.txt</c>.</summary>
    /// <param name="name">The name.</param>
    /// <param name="isFolder">Whether it is a folder, whose name has no ending.</param>
    /// <param name="isFree">Asks whether nobody has a name.</param>
    public static string GetFree(string name, bool isFolder, Func<string, bool> isFree)
    {
        // .gitignore is a name and no ending.
        var ending = isFolder || name.LastIndexOf('.') <= 0 ? "" : Path.GetExtension(name);
        var stem = name[..^ending.Length];
        for (var i = 2; ; i++)
        {
            var next = string.Create(CultureInfo.InvariantCulture, $"{stem} {i}{ending}");
            if (isFree(next))
            {
                return next;
            }
        }
    }

    /// <summary>Gets a text that is the same for two paths between which some disks see no difference.</summary>
    /// <param name="path">The path.</param>
    /// <param name="seesCase">Whether the disk sees a difference between <c>a</c> and <c>A</c>.</param>
    public static string GetLike(string path, bool seesCase = false)
    {
        try
        {
            return seesCase ? path.Normalize() : path.Normalize().ToUpperInvariant();
        }
        catch (ArgumentException)
        {
            // Half a letter, which some disks allow.
            return path.ToUpperInvariant();
        }
    }

    /// <summary>Gets another hidden name for something that is not complete.</summary>
    public static string GetPart() => $"{PartStart}{Random.Shared.GetHexString(8, lowercase: true)}{PartEnd}";

    /// <summary>Gets whether a name is one of <see cref="GetPart"/>.</summary>
    public static bool IsPart(ReadOnlySpan<char> name) => name.StartsWith(PartStart, StringComparison.Ordinal) && name.EndsWith(PartEnd, StringComparison.Ordinal);
}
