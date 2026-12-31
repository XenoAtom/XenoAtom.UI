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
    /// <param name="others">The names of all that is in the folders of the files, by the path. A disk can refuse a name for another reason, and then nothing is renamed.</param>
    public IReadOnlyList<NewName> Apply(IReadOnlyList<FileEntry> files, IReadOnlySet<string> others)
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
            free.Add(FileNames.GetLike(files[i].Path));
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
                : others.Contains(path) && !free.Contains(path) ? "This name is taken."
                : null);
        }

        return result;

        static string GetPath(FileEntry file, string name) => FileNames.GetLike(Path.Join(file.Folder, name));
    }

    // .gitignore is a name and no ending, and a folder has none.
    private static (string Stem, string Ending) Split(FileEntry file)
    {
        var ending = file.IsFolder || file.Name.LastIndexOf('.') <= 0 ? "" : Path.GetExtension(file.Name);
        return (file.Name[..^ending.Length], ending);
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
