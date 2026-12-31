// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using Files.Model;
using XenoAtom.UI;

namespace Editor.Model;

/// <summary>The folder that is open: its tree, which follows the disk, and the names of all files in it.</summary>
public sealed class WorkFolder : IDisposable
{
    // A program that writes many files gives many hints. This is not seen as a delay.
    private static readonly TimeSpan s_quiet = TimeSpan.FromMilliseconds(120);

    private readonly TimeProvider _time;
    private readonly Dispatcher _dispatcher = Dispatcher.Current;
    private readonly FolderWalk _walk;
    private readonly Dictionary<string, IDisposable?> _watchers = new(StringComparer.Ordinal);
    private readonly HashSet<string> _hinted = new(StringComparer.Ordinal);
    private readonly State<bool> _isLoaded = new(false);
    private readonly State<string?> _error = new(null);
    private readonly State<string?> _branch = new(null);
    private readonly State<bool> _showsIgnored = new(false);
    private readonly State<int> _version = new(0);
    private IgnoreRules? _rules;
    private int _readCount;
    private bool _isWaiting;
    private bool _isDisposed;

    /// <summary>Opens a folder.</summary>
    /// <param name="disk">The disk.</param>
    /// <param name="path">The path of the folder.</param>
    /// <param name="time">The clock.</param>
    public WorkFolder(IDisk disk, string path, TimeProvider time)
    {
        (Disk, Path, _time) = (disk, path, time);
        _walk = new FolderWalk(disk, path);
        Name = System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(path)) is { Length: > 0 } name ? name : path;
        Files = new FileIndex(_walk);
        Loading = ReadAsync();
    }

    /// <summary>Gets the disk.</summary>
    public IDisk Disk { get; }

    /// <summary>Gets the path of the folder.</summary>
    public string Path { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets what is in it.</summary>
    public BindableList<TreeNode> Items { get; } = [];

    /// <summary>Gets the names of all files.</summary>
    public FileIndex Files { get; }

    /// <summary>Gets whether <see cref="Items"/> was read.</summary>
    public bool IsLoaded => _isLoaded.Value;

    /// <summary>Gets why it cannot be read, or <see langword="null"/>.</summary>
    public string? Error => _error.Value;

    /// <summary>Gets the branch of git, or <see langword="null"/>.</summary>
    public string? Branch => _branch.Value;

    /// <summary>Gets a number that grows when something in the tree has changed.</summary>
    public int Version => _version.Value;

    /// <summary>Gets or sets whether the tree has also what <c>.gitignore</c> leaves out.</summary>
    public bool ShowsIgnored
    {
        get => _showsIgnored.Value;
        set
        {
            if (value != _showsIgnored.Peek())
            {
                _showsIgnored.Value = value;
                Refresh();
            }
        }
    }

    /// <summary>Gets a task that ends when the folder was read for the first time. It never fails.</summary>
    public Task Loading { get; }

    /// <summary>Gets the full path of something in the folder.</summary>
    /// <param name="way">Its way.</param>
    public string GetPath(string way) => _walk.GetPath(way);

    /// <summary>Gets the way of a file, or <see langword="null"/> when it is not in the folder.</summary>
    /// <param name="path">Its full path.</param>
    public string? GetWay(string path) => _walk.GetWay(path);

    /// <summary>Reads the open folder again, and all folders of the tree that were read.</summary>
    public void Refresh()
    {
        Refresh("");
        foreach (var folder in GetRead(Items).ToArray())
        {
            Refresh(folder.Way);
        }
    }

    /// <summary>Says which folders somebody can see. Only these are watched, because a system has few watchers.</summary>
    /// <param name="ways">Their ways.</param>
    public void Watch(IEnumerable<string> ways)
    {
        if (_isDisposed)
        {
            return;
        }

        var wanted = new HashSet<string>(ways, StringComparer.Ordinal) { "" };
        foreach (var way in _watchers.Keys.Where(way => !wanted.Contains(way)).ToArray())
        {
            _watchers.Remove(way, out var watcher);
            watcher?.Dispose();
        }

        foreach (var way in wanted)
        {
            if (!_watchers.ContainsKey(way))
            {
                _watchers[way] = Disk.Watch(GetPath(way), () => DiskThread.Tell(_dispatcher, static hint => hint.Folder.OnHint(hint.Way), (Folder: this, Way: way)));

                // What has changed while nobody watched.
                if (_isLoaded.Peek())
                {
                    Refresh(way);
                }
            }
        }
    }

    /// <summary>Finds a node that the tree has read, or <see langword="null"/>.</summary>
    /// <param name="way">Its way.</param>
    public TreeNode? Find(string way)
    {
        var items = Items;
        for (var start = 0; ;)
        {
            var end = way.IndexOf('/', start);
            var name = end < 0 ? way.AsSpan(start) : way.AsSpan(start, end - start);
            TreeNode? found = null;
            foreach (var node in items)
            {
                if (name.SequenceEqual(node.Name))
                {
                    found = node;
                    break;
                }
            }

            if (found is null || end < 0 || end == way.Length - 1)
            {
                return found;
            }

            if (found.Children is not { } children)
            {
                return null;
            }

            (items, start) = (children.Items, end + 1);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _isDisposed = true;
        foreach (var watcher in _watchers.Values)
        {
            watcher?.Dispose();
        }

        _watchers.Clear();
        Files.Dispose();
    }

    /// <summary>Reads a folder of the tree when somebody opens it.</summary>
    internal async Task<IReadOnlyList<TreeNode>> ReadAsync(TreeNode folder, CancellationToken cancellationToken)
    {
        var (around, showsIgnored) = (GetRules(folder.Parent), _showsIgnored.Peek());
        var (entries, rules) = await DiskThread.Run(() => _walk.ReadFolder(around, folder.Way, showsIgnored)).WaitAsync(cancellationToken);
        folder.Rules = rules;
        return [.. entries.Select(entry => new TreeNode(this, folder, entry))];
    }

    private static IEnumerable<TreeNode> GetRead(IEnumerable<TreeNode> nodes)
        => nodes.Where(static node => node.Children is { IsLoaded: true } or { IsLoading: true }).SelectMany(static node => GetRead(node.Children!.Items).Prepend(node));

    private IgnoreRules? GetRules(TreeNode? folder) => folder is null ? _rules : folder.Rules;

    private async Task ReadAsync()
    {
        await ReadAgainAsync(null);
        _isLoaded.Value = true;
    }

    private void OnHint(string way)
    {
        if (_isDisposed)
        {
            return;
        }

        _hinted.Add(way);
        if (!_isWaiting)
        {
            _isWaiting = true;
            WaitForQuiet();
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void WaitForQuiet()
    {
        await Task.Delay(s_quiet, _time);
        _isWaiting = false;
        var ways = _hinted.ToArray();
        _hinted.Clear();
        foreach (var way in ways)
        {
            Refresh(way);
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void Refresh(string way) => await RefreshAsync(way);

    /// <summary>Reads one folder of the tree again, when the tree has read it before.</summary>
    /// <param name="way">Its way, or an empty text for the open one.</param>
    internal async Task RefreshAsync(string way)
    {
        if (way.Length == 0)
        {
            await ReadAgainAsync(null);
        }
        else if (Find(way) is { Children: { } children } folder)
        {
            if (children.IsLoading)
            {
                // It can have begun with other rules.
                await children.LoadAsync();
            }

            if (children.IsLoaded)
            {
                await ReadAgainAsync(folder);
            }
        }
    }

    /// <summary>Reads a folder, and those in it that are open when they have other rules now.</summary>
    /// <param name="folder">The folder, or <see langword="null"/> for the open one.</param>
    private async Task ReadAgainAsync(TreeNode? folder)
    {
        var (around, showsIgnored) = (GetRules(folder?.Parent), _showsIgnored.Peek());
        var count = folder is null ? ++_readCount : ++folder.ReadCount;
        try
        {
            var (entries, rules, branch) = await DiskThread.Run(() =>
            {
                var (entries, rules) = _walk.ReadFolder(folder is null ? _walk.ReadRulesAround() : around, folder?.Way ?? "", showsIgnored);
                return (entries, rules, folder is null ? _walk.ReadBranch() : null);
            });

            // A disk can give the older answer last.
            if (_isDisposed || count != (folder?.ReadCount ?? _readCount) || (folder is not null && Find(folder.Way) != folder))
            {
                return;
            }

            var hasOtherRules = !IgnoreRules.AreSame(rules, folder is null ? _rules : folder.Rules);
            if (folder is null)
            {
                (_rules, _branch.Value, _error.Value) = (rules, branch, null);
            }
            else
            {
                folder.Rules = rules;
            }

            Apply(folder, entries);
            if (hasOtherRules)
            {
                var items = folder is null ? Items : folder.Children!.Items;
                await Task.WhenAll(items.Where(static node => node.Children is not null).ToArray().Select(node => RefreshAsync(node.Way)));
            }
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            // A folder that has gone goes from the one around it, which gets a hint of its own.
            if (folder is null && !_isDisposed && count == _readCount)
            {
                _error.Value = exception.Message;
            }
        }
    }

    /// <summary>Changes only what is different, so that the tree keeps what is open and where somebody is.</summary>
    private void Apply(TreeNode? folder, List<WalkedEntry> entries)
    {
        var items = folder is null ? Items : folder.Children!.Items;
        var isChanged = false;
        for (var i = 0; i < entries.Count || i < items.Count;)
        {
            if (i < items.Count && i < entries.Count && items[i].IsSame(entries[i]))
            {
                i++;
                continue;
            }

            isChanged = true;

            // Both are in the same order. So a node that is not among the entries goes, and all others are new.
            var isGone = i < items.Count && !IsIn(entries, i, items[i]);
            if (isGone)
            {
                items.RemoveAt(i);
            }
            else
            {
                items.Insert(i, new TreeNode(this, folder, entries[i]));
                i++;
            }
        }

        if (isChanged)
        {
            _version.Value = _version.Peek() + 1;
        }

        static bool IsIn(List<WalkedEntry> entries, int start, TreeNode node)
        {
            for (var i = start; i < entries.Count; i++)
            {
                if (node.IsSame(entries[i]))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
