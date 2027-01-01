// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>What a list needs to know of its items for the way of the keyboard. An item is a number, so nobody has to make something for each.</summary>
internal interface IItemList
{
    int ItemCount { get; }

    /// <summary>Gets the language of the texts, which decides what letters are the same.</summary>
    CultureInfo Language { get; }

    /// <summary>Gets whether an item can be chosen now.</summary>
    bool CanUse(int index);

    /// <summary>Gets the text by which somebody finds an item.</summary>
    string GetText(int index);

    /// <summary>Finds the first item from an index on that is here, or a number behind the last one. Nobody knows the text of the others.</summary>
    int FindHere(int index) => index;
}

/// <summary>The way through a list.</summary>
internal static class ItemWay
{
    /// <summary>Finds the first item on a way that can be used.</summary>
    /// <param name="list">The list.</param>
    /// <param name="index">Where the way begins. It can be outside of the list.</param>
    /// <param name="step">1 or -1.</param>
    /// <returns>The item, or -1.</returns>
    public static int Find(IItemList list, int index, int step)
    {
        var count = list.ItemCount;
        for (index = step > 0 ? Math.Max(index, 0) : Math.Min(index, count - 1); index >= 0 && index < count; index += step)
        {
            if (list.CanUse(index))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Finds the item to which a key goes.</summary>
    /// <param name="list">The list.</param>
    /// <param name="from">The current item, or -1.</param>
    /// <param name="key">The key.</param>
    /// <param name="page">How many items a page has.</param>
    /// <returns>The item, or -1 when it is no key for a list or nothing is there. At the end of the list it is the current one.</returns>
    public static int Find(IItemList list, int from, Key key, int page)
    {
        var (count, step) = (list.ItemCount, key is Key.Up or Key.End or Key.PageUp ? -1 : 1);
        page = Math.Max(page, 1);
        var wanted = key switch
        {
            Key.Down => from + 1,
            Key.Up => from < 0 ? count - 1 : from - 1,
            Key.Home => 0,
            Key.End => count - 1,
            Key.PageDown => (int)Math.Min((long)Math.Max(from, 0) + page, count - 1),
            Key.PageUp => Math.Max(from - page, 0),
            _ => -1,
        };
        if (wanted < 0 && key is not Key.Up)
        {
            return -1;
        }

        var found = Find(list, wanted, step);

        // The last ones on the way can be disabled.
        return found >= 0 ? found : key is Key.Up or Key.Down ? from : Find(list, wanted, -step);
    }
}
