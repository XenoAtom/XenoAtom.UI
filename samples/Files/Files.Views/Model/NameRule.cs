// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace Files.Model;

/// <summary>What happens to the names of several files.</summary>
internal enum NameChange
{
    /// <summary>All get the same name with a number.</summary>
    Number,

    /// <summary>A part of each name is another one.</summary>
    Replace,

    /// <summary>Each name gets something before or after it.</summary>
    Add,
}

/// <summary>How several files get new names. The ending of a file always stays.</summary>
internal sealed record NameRule
{
    public NameChange Change { get; init; }

    /// <summary>Gets the name before the number.</summary>
    public string Name { get; init; } = "";

    /// <summary>Gets the number of the first file.</summary>
    public int Start { get; init; } = 1;

    public string Find { get; init; } = "";

    public string With { get; init; } = "";

    public string Before { get; init; } = "";

    public string After { get; init; } = "";

    /// <summary>Finds a name that the files have in common, or takes the one of the folder.</summary>
    public static string FindName(IReadOnlyList<FileEntry> files, string folder)
    {
        var common = Split(files[0]).Stem;
        foreach (var file in files)
        {
            var stem = Split(file).Stem;
            common = common[..common.AsSpan().CommonPrefixLength(stem)];
        }

        common = common.TrimEnd().TrimEnd([.. "0123456789"]).TrimEnd(' ', '-', '_', '(', '.', '#');
        return common.Length > 2 ? common : folder;
    }

    /// <summary>Gets the new name of each file, and what is wrong with it.</summary>
    /// <param name="files">The files, in the order of their numbers.</param>
    /// <param name="others">What is in the folders of the files. A disk can refuse a name for another reason, and then nothing is renamed.</param>
    public IReadOnlyList<NewName> Apply(IReadOnlyList<FileEntry> files, TakenNames others)
    {
        var digits = Math.Max(1, (Start + files.Count - 1).ToString(CultureInfo.InvariantCulture).Length);
        var names = new string[files.Count];
        var count = new Dictionary<string, int>(StringComparer.Ordinal);
        var free = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < files.Count; i++)
        {
            var (stem, ending) = Split(files[i]);
            var next = Change switch
            {
                NameChange.Number => $"{Name.Trim()}{(Name.AsSpan().Trim().IsEmpty ? "" : " ")}{(Start + i).ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0')}",
                NameChange.Replace => Find.Length == 0 ? stem : stem.Replace(Find, With, StringComparison.Ordinal),
                _ => Before + stem + After,
            };

            // Nobody sees a space at the start or the end, and then nobody finds the file.
            names[i] = next == stem ? files[i].Name : next.Trim() + ending;
            var path = GetPath(files[i], names[i]);
            count[path] = count.GetValueOrDefault(path) + 1;
            free.Add(others.GetLike(files[i].Path));
        }

        var result = new NewName[files.Count];
        for (var i = 0; i < files.Count; i++)
        {
            var path = GetPath(files[i], names[i]);
            var isNew = names[i] != files[i].Name;
            result[i] = new NewName(files[i], names[i], !isNew ? null
                : names[i].Length == Split(files[i]).Ending.Length ? "Nothing is left of the name."
                : FileNames.Check(names[i]) is { } error ? error
                : count[path] > 1 ? "Another one gets this name too."
                : others.Paths.Contains(path) && !free.Contains(path) ? "This name is taken."
                : null);
        }

        return result;

        string GetPath(FileEntry file, string name) => others.GetLike(Path.Join(file.Folder, name));
    }

    // .gitignore is a name and no ending, and a folder has none.
    private static (string Stem, string Ending) Split(FileEntry file)
    {
        var ending = file.IsFolder || file.Name.LastIndexOf('.') <= 0 ? "" : Path.GetExtension(file.Name);
        return (file.Name[..^ending.Length], ending);
    }
}

/// <summary>The names that are in some folders already.</summary>
/// <param name="Paths">Their paths, as <see cref="GetLike"/> gives them.</param>
/// <param name="SeesCase">The folders on disks that see a difference between <c>a</c> and <c>A</c>.</param>
internal sealed record TakenNames(IReadOnlySet<string> Paths, IReadOnlySet<string> SeesCase)
{
    /// <summary>What counts while nobody has asked the disk.</summary>
    public static TakenNames None { get; } = new(new HashSet<string>(), new HashSet<string>());

    /// <summary>Reads what is in some folders. It asks the disk, so it does not run on the UI thread.</summary>
    public static TakenNames Read(IFileSource source, IReadOnlyList<string> folders)
    {
        var paths = folders.SelectMany(folder => source.Read(folder, new EntryTable(folder))).Select(static entry => entry.Path).ToHashSet(StringComparer.Ordinal);
        var names = new TakenNames(new HashSet<string>(), folders.Where(folder => SeesCaseIn(source, folder, paths)).ToHashSet(StringComparer.Ordinal));
        return names with { Paths = paths.Select(names.GetLike).ToHashSet(StringComparer.Ordinal) };
    }

    /// <summary>Gets the text by which two names are compared.</summary>
    public string GetLike(string path) => FileNames.GetLike(path, Path.GetDirectoryName(path) is { } folder && SeesCase.Contains(folder));

    // No system says it for each folder in the same way. A file that is also there under its name in the other case says it.
    private static bool SeesCaseIn(IFileSource source, string folder, HashSet<string> paths)
    {
        foreach (var path in paths)
        {
            if (Path.GetDirectoryName(path) != folder)
            {
                continue;
            }

            var name = Path.GetFileName(path);
            var upper = name.ToUpperInvariant();
            var other = Path.Join(folder, upper != name ? upper : name.ToLowerInvariant());
            if (other != path)
            {
                return paths.Contains(other) || source.Look(other) is null;
            }
        }

        return false;
    }
}

/// <summary>The new name of a file.</summary>
/// <param name="File">The file.</param>
/// <param name="Name">Its name afterwards.</param>
/// <param name="Problem">Why it cannot have it, or <see langword="null"/>.</param>
internal sealed record NewName(FileEntry File, string Name, string? Problem)
{
    /// <summary>Gets whether it is another name than before.</summary>
    public bool IsNew => Name != File.Name;
}
