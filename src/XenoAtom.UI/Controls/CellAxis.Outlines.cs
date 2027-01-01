// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <content>The groups of lines. Each run knows in how many groups it is, so they follow when lines come, go and move.</content>
public sealed partial class CellAxis
{
    private CellOutlines? _outlines;

    /// <summary>Gets the groups of lines that the user opens and closes, such as the months of a year below their sum.</summary>
    public CellOutlines Outlines => _outlines ??= new CellOutlines(this);

    /// <summary>Gets in how many groups the line is that is in most of them. Without any group it is 0.</summary>
    internal int Deepest
    {
        get
        {
            Watch();
            return _root == None ? 0 : _nodes[_root].Highest;
        }
    }

    /// <summary>Gets what a line is like.</summary>
    internal CellAxisRun GetRun(int index)
    {
        Watch();
        return _nodes[FindNode(index)].Run;
    }

    /// <summary>Finds the next line that is in so many groups, or in fewer.</summary>
    /// <param name="index">The first line that counts.</param>
    /// <param name="level">How many groups.</param>
    /// <param name="isInside">Whether it is in so many, or in fewer.</param>
    /// <returns>The line, or <see cref="Count"/> when there is none.</returns>
    internal int FindLevel(int index, int level, bool isInside)
    {
        Watch();
        return Find(_root, index) is >= 0 and var found ? found : PeekCount;

        int Find(int node, int first)
        {
            if (node == None || first >= _nodes[node].All || !HasLevel(node, level, isInside))
            {
                return -1;
            }

            ref readonly var at = ref _nodes[node];
            var before = at.Left == None ? 0 : _nodes[at.Left].All;
            if (first < before && Find(at.Left, first) is >= 0 and var left)
            {
                return left;
            }

            if (first < before + at.Run.Count && at.Run.Level >= level == isInside)
            {
                return Math.Max(first, before);
            }

            return Find(at.Right, Math.Max(0, first - before - at.Run.Count)) is >= 0 and var right ? before + at.Run.Count + right : -1;
        }
    }

    /// <summary>Finds the last line before another one that is in so many groups, or in fewer.</summary>
    /// <param name="index">The line after those that count.</param>
    /// <param name="level">How many groups.</param>
    /// <param name="isInside">Whether it is in so many, or in fewer.</param>
    /// <returns>The line, or -1.</returns>
    internal int FindLevelBefore(int index, int level, bool isInside)
    {
        Watch();
        return Find(_root, index);

        int Find(int node, int end)
        {
            if (node == None || end <= 0 || !HasLevel(node, level, isInside))
            {
                return -1;
            }

            ref readonly var at = ref _nodes[node];
            var before = at.Left == None ? 0 : _nodes[at.Left].All;
            if (Find(at.Right, end - before - at.Run.Count) is >= 0 and var right)
            {
                return before + at.Run.Count + right;
            }

            return end > before && at.Run.Level >= level == isInside ? before + Math.Min(end - before, at.Run.Count) - 1 : Find(at.Left, end);
        }
    }

    /// <summary>Changes the groups of some lines.</summary>
    internal void SetGroups(int first, int count, Func<CellAxisRun, CellAxisRun> change) => Update(first, count, change);

    /// <summary>Gets what a new line between two others is like: it is in the groups that go on over it.</summary>
    private CellAxisRun GetBetween(int index)
    {
        if (index <= 0 || index >= PeekCount)
        {
            return default;
        }

        var (before, after) = (_nodes[FindNode(index - 1)].Run, _nodes[FindNode(index)].Run);
        var level = Math.Min(before.Level, after.Level);
        return new CellAxisRun(0, 0, false, level, (byte)(before.Closed & after.Closed & ((1 << level) - 1)));
    }

    private bool HasLevel(int node, int level, bool isInside) => isInside ? _nodes[node].Highest >= level : _nodes[node].Lowest < level;
}
