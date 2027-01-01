// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>
/// The groups of the rows or of the columns of a <see cref="CellAxis"/>, which a user opens and closes. Groups can have others in them. A <see cref="CellGrid"/> shows them beside its titles when there are any.
/// </summary>
/// <remarks>
/// <para>Each line knows in how many groups it is. So lines of one level that touch each other are one group, and two groups need a line between them: the one with the sum, which has the button.</para>
/// <para>Groups follow when lines are inserted, removed and moved, and <see cref="CellAxis.Insert(int, CellAxisPart)"/> brings them back exactly.</para>
/// </remarks>
/// <example>
/// <code>
/// var rows = new CellAxis(100, 24);
///
/// // The months of a quarter, and the quarters of a year. The sums are in the rows 3, 7 and 8.
/// rows.Outlines.Group(0, 3);
/// rows.Outlines.Group(4, 3);
/// rows.Outlines.Group(0, 8);
///
/// // Shows the quarters, and no month.
/// rows.Outlines.ShowLevels(1);
/// </code>
/// </example>
public sealed class CellOutlines
{
    /// <summary>How many groups can be one in the other.</summary>
    public const int MostLevels = 8;

    private readonly CellAxis _axis;
    private readonly State<bool> _isSummaryFirst = new(false);

    internal CellOutlines(CellAxis axis) => _axis = axis;

    /// <summary>Gets in how many groups the line is that is in most of them. Without any group it is 0.</summary>
    public int LevelCount => _axis.Deepest;

    /// <summary>Gets or sets whether the line that stands for a group is before it. By default it is after it, as a sum is below its numbers. It has the button, and stays when the group is closed.</summary>
    public bool IsSummaryFirst
    {
        get => _isSummaryFirst.Value;
        set => _isSummaryFirst.Value = value;
    }

    /// <summary>Gets in how many groups a line is.</summary>
    /// <param name="index">The line.</param>
    /// <returns>The number, and 0 when it is in none.</returns>
    /// <exception cref="ArgumentOutOfRangeException">There is no such line.</exception>
    public int GetLevel(int index) => _axis.GetRun(index).Level;

    /// <summary>Finds the group in which a line is.</summary>
    /// <param name="index">The line.</param>
    /// <param name="level">The level of the group, from 1 for the outermost one.</param>
    /// <returns>The group, or <see langword="null"/> when the line is in no group of this level.</returns>
    /// <exception cref="ArgumentOutOfRangeException">There is no such line, or <paramref name="level"/> is less than 1.</exception>
    public CellOutline? Find(int index, int level)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        if (_axis.GetRun(index).Level < level)
        {
            return null;
        }

        var first = _axis.FindLevelBefore(index, level, isInside: false) + 1;
        var count = _axis.FindLevel(index, level, isInside: false) - first;

        // Two groups can become one when the lines between them go. While lines of it are seen, it is open.
        return new CellOutline(first, count, level, (_axis.GetClosedForAll(first, count) & GetBit(level)) == 0);
    }

    /// <summary>Puts lines into a group. Groups that are wholly in it go a level deeper. Where it touches a group of its level, both become one.</summary>
    /// <param name="first">The first line.</param>
    /// <param name="count">How many.</param>
    /// <exception cref="ArgumentOutOfRangeException">Not all of these lines exist.</exception>
    /// <exception cref="InvalidOperationException">A line is in <see cref="MostLevels"/> groups already, or a grid on another thread shows it.</exception>
    public void Group(int first, int count)
    {
        var (lowest, highest) = Verify(first, count);
        if (highest == MostLevels)
        {
            throw new InvalidOperationException($"A line cannot be in more than {MostLevels} groups.");
        }

        if (count > 0)
        {
            // The groups in it go a level deeper, and keep being open or closed.
            _axis.SetGroups(first, count, run => run with { Level = (byte)(run.Level + 1), Closed = Spread(run.Closed, lowest) });
            Open(first, lowest + 1);
        }
    }

    /// <summary>Takes lines out of the innermost group in which all of them are. When not all are in one, those that are in a group leave the outermost one. What only this group has hidden is shown.</summary>
    /// <param name="first">The first line.</param>
    /// <param name="count">How many.</param>
    /// <exception cref="ArgumentOutOfRangeException">Not all of these lines exist.</exception>
    /// <exception cref="InvalidOperationException">A grid on another thread shows it.</exception>
    public void Ungroup(int first, int count)
    {
        var level = Math.Max(1, Verify(first, count).Lowest);
        _axis.SetGroups(first, count, run => run.Level < level ? run : run with { Level = (byte)(run.Level - 1), Closed = (byte)((run.Closed & (GetBit(level) - 1)) | ((run.Closed >> level) << (level - 1))) });
    }

    /// <summary>Opens the group in which a line is. Closed groups in it stay closed. Without such a group nothing happens.</summary>
    /// <param name="index">The line.</param>
    /// <param name="level">The level of the group, from 1 for the outermost one.</param>
    /// <exception cref="ArgumentOutOfRangeException">There is no such line, or <paramref name="level"/> is less than 1.</exception>
    /// <exception cref="InvalidOperationException">A grid on another thread shows it.</exception>
    public void Open(int index, int level)
    {
        if (Peek(index, level) is { } group)
        {
            _axis.SetGroups(group.First, group.Count, run => run with { Closed = (byte)(run.Closed & ~GetBit(level)) });
        }
    }

    /// <summary>Closes the group in which a line is, so that its lines are hidden. Without such a group nothing happens.</summary>
    /// <param name="index">The line.</param>
    /// <param name="level">The level of the group, from 1 for the outermost one.</param>
    /// <exception cref="ArgumentOutOfRangeException">There is no such line, or <paramref name="level"/> is less than 1.</exception>
    /// <exception cref="InvalidOperationException">A grid on another thread shows it.</exception>
    public void Close(int index, int level)
    {
        if (Peek(index, level) is { } group)
        {
            _axis.SetGroups(group.First, group.Count, run => run with { Closed = (byte)(run.Closed | GetBit(level)) });
        }
    }

    /// <summary>Opens the groups of the first levels, and closes all others.</summary>
    /// <param name="count">How many levels are open. With 0, only lines are left that are in no group.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">A grid on another thread shows it.</exception>
    public void ShowLevels(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        using var untracked = Run.Untracked();
        var open = (1 << Math.Min(count, MostLevels)) - 1;
        _axis.SetGroups(0, _axis.Count, run => run with { Closed = (byte)(((1 << run.Level) - 1) & ~open) });
    }

    /// <summary>Finds the group whose button is at a line.</summary>
    internal CellOutline? FindByButton(int index, int level)
    {
        if (_axis.GetRun(index).Level >= level)
        {
            return null;
        }

        return IsSummaryFirst ? FindNext() ?? FindBefore() : FindBefore() ?? FindNext();

        // Nothing that can be seen is between the group and its button.
        CellOutline? FindBefore()
            => _axis.FindLevelBefore(index, level, isInside: true) is >= 0 and var line && _axis.CountVisibleBefore(line + 1) == _axis.CountVisibleBefore(index)
                && Find(line, level) is { } group && IsButtonAfter(group) == true ? group : null;

        CellOutline? FindNext()
            => _axis.FindLevel(index + 1, level, isInside: true) is var line && line < _axis.Count && _axis.CountVisibleBefore(line) == _axis.CountVisibleBefore(index + 1)
                && Find(line, level) is { } group && IsButtonAfter(group) == false ? group : null;
    }

    /// <summary>Gets whether the button of a group is after it or before it, or <see langword="null"/> when no other line can be seen. At the end of all lines there is none for it, so it goes to the other side.</summary>
    internal bool? IsButtonAfter(in CellOutline group)
    {
        var (hasBefore, hasAfter) = (_axis.CountVisibleBefore(group.First) > 0, _axis.CountVisibleBefore(group.First + group.Count) < _axis.VisibleCount);
        return !hasBefore && !hasAfter ? null : IsSummaryFirst ? !hasBefore : hasAfter;
    }

    private static int GetBit(int level) => 1 << (level - 1);

    /// <summary>Makes room for a level after some others.</summary>
    private static byte Spread(byte closed, int count)
    {
        var kept = (1 << count) - 1;
        return (byte)((closed & kept) | ((closed & ~kept) << 1));
    }

    private CellOutline? Peek(int index, int level)
    {
        using var untracked = Run.Untracked();
        return Find(index, level);
    }

    private (int Lowest, int Highest) Verify(int first, int count)
    {
        using var untracked = Run.Untracked();
        ArgumentOutOfRangeException.ThrowIfNegative(first);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, _axis.Count - first);
        var (lowest, highest) = (MostLevels, 0);
        for (var level = 1; level <= MostLevels && count > 0; level++)
        {
            lowest = lowest == MostLevels && _axis.FindLevel(first, level, isInside: false) < first + count ? level - 1 : lowest;
            highest = _axis.FindLevel(first, level, isInside: true) < first + count ? level : highest;
        }

        return (lowest, highest);
    }
}

/// <summary>A group of rows or columns, see <see cref="CellOutlines"/>.</summary>
/// <param name="First">The first line.</param>
/// <param name="Count">How many lines are in it, with those of the groups in it.</param>
/// <param name="Level">Its level, from 1 for the outermost one.</param>
/// <param name="IsOpen">Whether it is open.</param>
public readonly record struct CellOutline(int First, int Count, int Level, bool IsOpen);
