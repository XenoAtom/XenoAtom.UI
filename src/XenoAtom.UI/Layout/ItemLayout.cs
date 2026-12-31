// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI;

/// <summary>
/// The places of very many items in lines below each other, of which most were never measured. A line has one item, or in a list of tiles several. All numbers are in pixels, so a sum of
/// millions of them is exact.
/// </summary>
internal abstract class ItemLayout
{
    /// <summary>Gets the number of items.</summary>
    public abstract int Count { get; }

    /// <summary>Gets the height of an item that nobody has measured.</summary>
    public abstract int Estimate { get; }

    /// <summary>Gets whether <see cref="Estimate"/> comes from somewhere. Before the first item was measured, it can be far too low.</summary>
    public abstract bool HasEstimate { get; }

    /// <summary>Gets the height of all lines.</summary>
    public abstract long Total { get; }

    /// <summary>Begins again with items of which no height is known.</summary>
    /// <param name="count">How many.</param>
    /// <param name="estimate">Their height, or 0 to keep the estimate.</param>
    public abstract void Reset(int count, int estimate = 0);

    /// <summary>Some more items were measured, and the others can have another estimate now.</summary>
    public abstract void Improve();

    /// <summary>Gets how far the line of an item is from the top. For the number of items it is the end.</summary>
    public abstract long GetTop(int index);

    /// <summary>Gets the height of the line of an item.</summary>
    public abstract int GetHeight(int index);

    /// <summary>Gets whether the height of an item is not only expected.</summary>
    public abstract bool IsKnown(int index);

    /// <summary>Finds the first item of the line at a distance from the top, or the nearest one. Without items it is -1.</summary>
    public abstract int Find(long y);

    /// <summary>Gets the first and the last item of the line of an item.</summary>
    public virtual (int First, int Last) GetLine(int index) => (index, index);

    /// <summary>Gets a number that is another one when a line can have other items or sides, although the items are the same.</summary>
    public virtual int Version => 0;

    /// <summary>Gets which items of a line are between two sides, in pixels from its start. A line with one item has it everywhere.</summary>
    public virtual (int First, int Last) GetTouched(int line, int left, int right) => (line, line);

    /// <summary>Gets whether an item with this height changes the places of others.</summary>
    /// <param name="row">The row that was measured.</param>
    /// <param name="index">Its item.</param>
    /// <param name="height">Its height.</param>
    public virtual bool WouldChange(ItemRow row, int index, int height) => GetHeight(index) != height;

    /// <summary>An item was measured.</summary>
    /// <param name="row">The row that was measured.</param>
    /// <param name="index">Its item.</param>
    /// <param name="height">Its height.</param>
    public abstract void Measured(ItemRow row, int index, int height);

    /// <summary>The app says how high an item is, which nobody has measured.</summary>
    /// <param name="index">The item.</param>
    /// <param name="height">Its height.</param>
    public virtual void SetKnown(int index, int height) => throw new NotSupportedException();

    /// <summary>Takes what is known from a layout for another width, as the best that is known until the rows are measured again.</summary>
    public abstract void StartFrom(ItemLayout other, ReadOnlySpan<ItemRow> rows);

    /// <summary>Some items come.</summary>
    public abstract void Insert(int index, int count);

    /// <summary>Some items go.</summary>
    public abstract void Remove(int index, int count);

    /// <summary>Some items are other ones now.</summary>
    public virtual void Replace()
    {
    }

    /// <summary>Gets whether a line has several items. Then <see cref="GetSide"/> says where they are in it.</summary>
    public virtual bool HasSides => false;

    /// <summary>Gets whether the height of the lines does not depend on what the items show, in a list with several items in a line.</summary>
    public virtual bool IsFixedHeight => false;

    /// <summary>Gets where each place for an item begins, also the one behind the last item, or <see langword="null"/> when the place of an item depends on the others.</summary>
    /// <param name="place">The number of the place.</param>
    public virtual (long Top, int Left)? GetCell(int place) => null;

    /// <summary>Gets where an item is in its line, and how wide it is.</summary>
    public virtual (int Left, int Width) GetSide(int index) => throw new NotSupportedException();

    /// <summary>Sets what tiles depend on.</summary>
    /// <param name="settings">The settings of a list of tiles.</param>
    /// <param name="scale">How many pixels a unit has.</param>
    public virtual void Configure(in TileSettings settings, double scale)
    {
    }

    /// <summary>Sets the width of a line, or infinity when somebody asks how much is wanted.</summary>
    public virtual void SetWidth(double width)
    {
    }

    /// <summary>Gets the width that a list wants when a row wants this one.</summary>
    public virtual double GetWanted(double width) => width;
}
