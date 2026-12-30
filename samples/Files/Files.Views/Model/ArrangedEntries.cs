// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;

namespace Files.Model;

/// <summary>
/// Files in their order, without those that nobody wants to see. It sorts and filters on the thread that reads the disk, and tells the list on the UI thread only what has to change there. One thread at
/// a time uses it.
/// </summary>
internal sealed class ArrangedEntries
{
    // With more changes nobody can follow what goes where, and the whole list is as fast.
    private const int MostEdits = 64;

    private FileEntry[] _sorted = [];
    private FileEntry[] _shown = [];
    private FileOrder? _order;
    private FileFilter? _filter;

    /// <summary>Gets how many files there are.</summary>
    public int Count => _sorted.Length;

    /// <summary>Takes other files, another order or another filter.</summary>
    /// <param name="changes">What has changed in the files, one after the other.</param>
    /// <param name="order">The order.</param>
    /// <param name="filter">The filter.</param>
    /// <returns>What the list has to do.</returns>
    public EntryUpdate Update(IReadOnlyList<EntryChange> changes, FileOrder order, FileFilter filter)
    {
        var isSame = order == _order && filter == _filter;
        var gone = new HashSet<FileEntry>(ReferenceEqualityComparer.Instance);
        foreach (var change in changes)
        {
            gone.UnionWith(change.Gone);
        }

        // One that has come and gone meanwhile was never here.
        var rest = gone.Count == 0 ? _sorted : Array.FindAll(_sorted, entry => !gone.Contains(entry));
        FileEntry[] fresh = [.. changes.SelectMany(static change => change.Fresh).Where(entry => !gone.Contains(entry))];
        if (order != _order)
        {
            _sorted = order.Sort([.. rest, .. fresh]);
        }
        else if (fresh.Length > 0 || rest.Length != _sorted.Length)
        {
            _sorted = Merge(rest, order.Sort(fresh), order);
        }

        (_order, _filter) = (order, filter);
        var before = _shown;
        var shown = new List<FileEntry>(isSame ? before.Length + fresh.Length : _sorted.Length);
        var summary = new FolderSummary();
        foreach (var entry in _sorted)
        {
            if (filter.MatchesName(entry))
            {
                var type = FileTypes.Get(entry);
                summary.Add(entry, type, filter.Recent);
                if (filter.MatchesChoice(entry, type))
                {
                    shown.Add(entry);
                }
            }
        }

        _shown = [.. shown];
        return new EntryUpdate(_shown, isSame ? FindEdits(before, _shown) : null, _sorted.Length, summary);
    }

    private static FileEntry[] Merge(FileEntry[] rest, FileEntry[] added, FileOrder order)
    {
        var all = new FileEntry[rest.Length + added.Length];
        var (i, j) = (0, 0);
        for (var k = 0; k < all.Length; k++)
        {
            all[k] = j == added.Length || (i < rest.Length && order.Compare(rest[i], added[j]) <= 0) ? rest[i++] : added[j++];
        }

        return all;
    }

    /// <summary>Finds the few changes from one list to another, or <see langword="null"/> when there are many.</summary>
    private static EntryEdit[]? FindEdits(FileEntry[] before, FileEntry[] after)
    {
        // What is the same at both ends is most of it. Only what is between has to be compared.
        var start = 0;
        while (start < before.Length && start < after.Length && ReferenceEquals(before[start], after[start]))
        {
            start++;
        }

        var (oldEnd, newEnd) = (before.Length, after.Length);
        while (oldEnd > start && newEnd > start && ReferenceEquals(before[oldEnd - 1], after[newEnd - 1]))
        {
            (oldEnd, newEnd) = (oldEnd - 1, newEnd - 1);
        }

        var kept = new HashSet<FileEntry>(ReferenceEqualityComparer.Instance);
        for (var k = start; k < newEnd; k++)
        {
            kept.Add(after[k]);
        }

        var edits = new List<EntryEdit>();
        var (i, j) = (start, start);
        while (i < oldEnd || j < newEnd)
        {
            if (edits.Count >= MostEdits)
            {
                return null;
            }

            if (i < oldEnd && j < newEnd && ReferenceEquals(before[i], after[j]))
            {
                (i, j) = (i + 1, j + 1);
            }
            else if (i < oldEnd && !kept.Contains(before[i]))
            {
                if (j < newEnd && before[i].Id == after[j].Id)
                {
                    // The same file at the same place, with another size or date.
                    edits.Add(new EntryEdit(EntryEditKind.Replace, j, after[j]));
                    (i, j) = (i + 1, j + 1);
                }
                else
                {
                    edits.Add(new EntryEdit(EntryEditKind.Remove, j, before[i]));
                    i++;
                }
            }
            else
            {
                // Both lists have the same order, so what is not from before is new here.
                Debug.Assert(j < newEnd);
                edits.Add(new EntryEdit(EntryEditKind.Insert, j, after[j]));
                j++;
            }
        }

        return [.. edits];
    }
}

/// <summary>What a list has to do to show other files.</summary>
/// <param name="Shown">All files that it shows after it.</param>
/// <param name="Edits">The changes one after the other, or <see langword="null"/> when there are many.</param>
/// <param name="TotalCount">How many files there are with those that are not shown.</param>
internal sealed record EntryUpdate(FileEntry[] Shown, EntryEdit[]? Edits, int TotalCount, FolderSummary Summary)
{
    /// <summary>Changes a list on the UI thread.</summary>
    public void Apply(BindableList<FileEntry> items)
    {
        if (Edits is null)
        {
            items.Clear();
            items.AddRange(Shown);
            return;
        }

        foreach (var (kind, index, entry) in Edits)
        {
            switch (kind)
            {
                case EntryEditKind.Insert:
                    items.Insert(index, entry);
                    break;
                case EntryEditKind.Remove:
                    items.RemoveAt(index);
                    break;
                default:
                    items[index] = entry;
                    break;
            }
        }
    }
}

internal enum EntryEditKind
{
    Insert,
    Remove,
    Replace,
}

/// <summary>One change of a list.</summary>
/// <param name="Kind">What happens.</param>
/// <param name="Index">Where, after all changes before this one.</param>
/// <param name="Entry">The file that comes or goes.</param>
internal readonly record struct EntryEdit(EntryEditKind Kind, int Index, FileEntry Entry);
