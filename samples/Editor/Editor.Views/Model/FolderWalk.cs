// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using Files.Model;

namespace Editor.Model;

/// <summary>Goes through a folder and all in it, in the order in which the tree shows it, without what nobody wants to see.</summary>
/// <param name="disk">The disk.</param>
/// <param name="root">The path of the folder.</param>
/// <remarks>Paths in it are "ways": they begin at the open folder and have <c>/</c> between their parts. That of a folder ends with <c>/</c>, and that of the open folder is empty.</remarks>
public sealed class FolderWalk(IDisk disk, string root)
{
    // Its files belong to git, whatever a .gitignore says.
    private const string GitFolder = ".git";
    private const string RulesName = ".gitignore";

    private static readonly CompareInfo s_names = CultureInfo.InvariantCulture.CompareInfo;

    /// <summary>Gets the path of the open folder.</summary>
    public string Root => root;

    /// <summary>Compares two names as the tree orders them: 9 comes before 10, and capital and small letters are the same.</summary>
    public static int CompareNames(string a, string b)
    {
        var order = s_names.Compare(a, b, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);
        return order != 0 ? order : string.CompareOrdinal(a, b);
    }

    /// <summary>Gets the full path of something.</summary>
    /// <param name="way">Its way.</param>
    public string GetPath(string way) => way.Length == 0 ? root : Path.Join(root, way.TrimEnd('/').Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Gets the way of a file, or <see langword="null"/> when it is not in the open folder.</summary>
    /// <param name="path">Its full path.</param>
    public string? GetWay(string path)
    {
        var start = Path.EndsInDirectorySeparator(root) ? root.Length : root.Length + 1;
        return path.Length > start && path.StartsWith(root, StringComparison.Ordinal) && Path.EndsInDirectorySeparator(path[..start]) ? path[start..].Replace(Path.DirectorySeparatorChar, '/') : null;
    }

    /// <summary>Reads the rules that come from around the open folder: those of the user, of the repository, and of the folders between.</summary>
    public IgnoreRules? ReadRulesAround()
    {
        // From the open folder up to the one with .git.
        var folders = new List<string>();
        for (var folder = root; folder is not null; folder = Path.GetDirectoryName(folder))
        {
            folders.Add(folder);
            if (!Has(folder, GitFolder))
            {
                continue;
            }

            var rules = ReadRulesOfRepository(folder, GetPlace(folder));
            for (var i = folders.Count - 1; i > 0; i--)
            {
                rules = TryRead(Path.Join(folders[i], RulesName)) is { } text ? IgnoreRules.Read(rules, GetPlace(folders[i]), text) : rules;
            }

            return rules;
        }

        return null;

        // A folder above the open one sees longer paths.
        string GetPlace(string folder) => folder.Length == root.Length ? "" : $"^{root[folder.Length..].TrimStart(Path.DirectorySeparatorChar).Replace(Path.DirectorySeparatorChar, '/')}/";
    }

    /// <summary>Reads one folder in the order of the tree.</summary>
    /// <param name="around">The rules of the folders around it.</param>
    /// <param name="way">Its way.</param>
    /// <param name="showsIgnored">Whether what is ignored is there too. The folder of git never is.</param>
    /// <returns>What is in it, and the rules that count there.</returns>
    public (List<WalkedEntry> Entries, IgnoreRules? Rules) ReadFolder(IgnoreRules? around, string way, bool showsIgnored)
    {
        var path = GetPath(way);
        var entries = disk.Read(path);

        // A repository in this one has rules of its own.
        var rules = way.Length > 0 && entries.Any(static entry => entry.Name == GitFolder) ? ReadRulesOfRepository(path, way) : around;
        if (entries.Any(static entry => entry is { Name: RulesName, IsFolder: false }) && TryRead(Path.Join(path, RulesName)) is { } text)
        {
            rules = IgnoreRules.Read(rules, way, text);
        }

        var found = new List<WalkedEntry>(entries.Count);
        foreach (var entry in entries)
        {
            if (entry.Name is GitFolder or ".DS_Store")
            {
                continue;
            }

            var isIgnored = rules?.IsIgnored(way + entry.Name, entry.IsFolder && !entry.IsLink) == true;
            if (!isIgnored || showsIgnored)
            {
                found.Add(new WalkedEntry(entry, isIgnored));
            }
        }

        found.Sort(static (a, b) => a.Entry.IsFolder != b.Entry.IsFolder ? (a.Entry.IsFolder ? -1 : 1) : CompareNames(a.Entry.Name, b.Entry.Name));
        return (found, rules);
    }

    /// <summary>Goes to each file. What is behind a link to a folder is left out, because it can lead back.</summary>
    /// <param name="cancellationToken">Ends it.</param>
    /// <returns>The files. A folder that cannot be read has none, unless it is the open one: then the exception of the disk comes.</returns>
    public IEnumerable<WalkedFile> GetFiles(CancellationToken cancellationToken)
    {
        // The last one on the stack is the next one. A folder is there before the files beside it, as in the tree.
        var open = new Stack<(string Way, IgnoreRules? Around, long Length)>([("", ReadRulesAround(), -1)]);
        while (open.TryPop(out var next))
        {
            if (next.Length >= 0)
            {
                yield return new WalkedFile(next.Way, next.Length);
                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();
            List<WalkedEntry> entries;
            IgnoreRules? rules;
            try
            {
                (entries, rules) = ReadFolder(next.Around, next.Way, showsIgnored: false);
            }
            catch (Exception exception) when (next.Way.Length > 0 && DiskThread.IsFromDisk(exception))
            {
                continue;
            }

            for (var i = entries.Count - 1; i >= 0; i--)
            {
                var entry = entries[i].Entry;
                if (!entry.IsFolder)
                {
                    open.Push((next.Way + entry.Name, null, entry.Length));
                }
                else if (!entry.IsLink)
                {
                    open.Push(($"{next.Way}{entry.Name}/", rules, -1));
                }
            }
        }
    }

    /// <summary>Finds the name of the branch in the repository around the open folder, or <see langword="null"/>.</summary>
    public string? ReadBranch()
    {
        for (var folder = root; folder is not null; folder = Path.GetDirectoryName(folder))
        {
            if (!Has(folder, GitFolder))
            {
                continue;
            }

            const string Branch = "ref: refs/heads/";
            return TryRead(Path.Join(FindGitFolder(folder), "HEAD"))?.Trim() is { Length: > 0 } head ? (head.StartsWith(Branch, StringComparison.Ordinal) ? head[Branch.Length..] : head[..Math.Min(8, head.Length)]) : null;
        }

        return null;
    }

    /// <summary>Finds the folder of git. In a worktree and in a submodule <c>.git</c> is a file that says where it is.</summary>
    private string FindGitFolder(string folder)
    {
        const string Link = "gitdir:";
        var git = Path.Join(folder, GitFolder);
        return TryRead(git) is { } link && link.StartsWith(Link, StringComparison.Ordinal) ? Path.GetFullPath(link[Link.Length..].Trim(), folder) : git;
    }

    /// <summary>Reads the rules that count in a whole repository. No file of it has them.</summary>
    private IgnoreRules? ReadRulesOfRepository(string folder, string place)
    {
        var rules = ReadRulesOfUser(place);

        // All worktrees have those of the first one.
        var git = FindGitFolder(folder);
        var common = TryRead(Path.Join(git, "commondir")) is { } way ? Path.GetFullPath(way.Trim(), git) : git;
        return TryRead(Path.Join(common, "info", "exclude")) is { } text ? IgnoreRules.Read(rules, place, text) : rules;
    }

    private IgnoreRules? ReadRulesOfUser(string place)
    {
        if (!disk.IsOfComputer)
        {
            return null;
        }

        var config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } own ? own : Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        return TryRead(Path.Join(config, "git", "ignore")) is { } text ? IgnoreRules.Read(null, place, text) : null;
    }

    private bool Has(string folder, string name)
    {
        try
        {
            return disk.Look(Path.Join(folder, name)) is not null;
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            return false;
        }
    }

    private string? TryRead(string path)
    {
        try
        {
            if (disk.Look(path) is not { IsFolder: false } file)
            {
                return null;
            }

            if (file.Length == 0)
            {
                // It can be a pipe, which waits for ever.
                return "";
            }

            using var reader = new StreamReader(disk.OpenRead(path), Encoding.UTF8);
            return reader.ReadToEnd();
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            return null;
        }
    }
}

/// <summary>Something in a folder that is shown.</summary>
/// <param name="Entry">What the disk says.</param>
/// <param name="IsIgnored">Whether a <c>.gitignore</c> leaves it out.</param>
public readonly record struct WalkedEntry(DiskEntry Entry, bool IsIgnored);

/// <summary>A file in the open folder.</summary>
/// <param name="Way">Its way.</param>
/// <param name="Length">The number of its bytes.</param>
public readonly record struct WalkedFile(string Way, long Length)
{
    /// <summary>Gets its name.</summary>
    public string Name => Way[(Way.LastIndexOf('/') + 1)..];
}
