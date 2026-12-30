// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Finds the items of a menu or a group. Other visuals can be around them, such as a panel, or an <see cref="If"/> that makes some. What a renderer has made is only a picture.</summary>
internal static class ItemTree
{
    /// <summary>Counts the items in the order of the tree.</summary>
    /// <typeparam name="T">The type of the items. What is in one of them does not count.</typeparam>
    /// <param name="root">The visual around them.</param>
    /// <param name="item">One of them, or <see langword="null"/>.</param>
    /// <param name="withDisabled">Whether those that cannot be used count too.</param>
    /// <returns>How many there are, and which one of them <paramref name="item"/> is, or -1.</returns>
    public static (int Count, int Index) Count<T>(Visual root, T? item, bool withDisabled = false) where T : Visual
    {
        var (count, index, isCounted) = Find(root, item, withDisabled);
        return (count, isCounted ? index : -1);
    }

    /// <summary>Gets one of the items that can be used, by its number among them.</summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="root">The visual around them.</param>
    /// <param name="index">The number.</param>
    public static T? Get<T>(Visual root, int index) where T : Visual
    {
        return Find(root, ref index);

        static T? Find(Visual visual, ref int index)
        {
            foreach (var child in visual.UntrackedChildren)
            {
                if (child is not T item || item.IsMadeByRenderer)
                {
                    if (child is not IOwnItems && Find(child, ref index) is { } found)
                    {
                        return found;
                    }
                }
                else if (IsShown(item) && item.IsEffectivelyEnabled && index-- == 0)
                {
                    return item;
                }
            }

            return null;
        }
    }

    /// <summary>Gets the next item that can be used. After the last one comes the first one.</summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="root">The visual around them.</param>
    /// <param name="from">Where the way begins, or <see langword="null"/> for the first or the last one.</param>
    /// <param name="step">1 or -1.</param>
    public static T? GetNext<T>(Visual root, T? from, int step) where T : Visual
    {
        var (count, index, isCounted) = Find(root, from, withDisabled: false);

        // One that was disabled meanwhile still has its place: the next one comes after it.
        index = index < 0 ? (step > 0 ? 0 : count - 1) : isCounted || step < 0 ? index + step : index;
        return count > 0 ? Get<T>(root, (index + count) % count) : null;
    }

    /// <summary>Counts the items, and those before one of them.</summary>
    /// <returns>How many there are, how many are before <paramref name="item"/> or -1 when it is not there, and whether it counts itself.</returns>
    private static (int Count, int Index, bool IsCounted) Find<T>(Visual root, T? item, bool withDisabled) where T : Visual
    {
        var (count, index, isCounted) = (0, -1, false);
        Visit(root);
        return (count, index, isCounted);

        void Visit(Visual visual)
        {
            foreach (var child in visual.PlacedChildren)
            {
                if (child is not T own || own.IsMadeByRenderer)
                {
                    if (child is not IOwnItems)
                    {
                        Visit(child);
                    }

                    continue;
                }

                var counts = IsShown(own) && (withDisabled || own.IsEffectivelyEnabled);
                if (ReferenceEquals(own, item))
                {
                    (index, isCounted) = (count, counts);
                }

                count += counts ? 1 : 0;
            }
        }
    }

    private static bool IsShown(Visual item) => item is { IsEffectivelyVisible: true, IsLeaving: false };
}

/// <summary>Something with items of its own, which do not belong to what is around it.</summary>
internal interface IOwnItems;

/// <summary>
/// Something with items of its own, as one group. For Tab the items are one stop, and what else is in the group has stops of its own.
/// </summary>
internal interface IItemGroup : IOwnItems
{
    /// <summary>Gets the item to which Tab goes, or <see langword="null"/> for the first one that can have the keyboard.</summary>
    Visual? Entry { get; }

    /// <summary>Gets whether a visual is one of the items, or in one.</summary>
    bool HasItem(Visual visual);
}
