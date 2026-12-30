// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Controls;

/// <summary>Which items a list shows, and in which order.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <param name="Filter">Says whether an item is there, or <see langword="null"/> for all.</param>
/// <param name="Order">Compares two items, or <see langword="null"/> for the order of the source.</param>
/// <param name="Group">Gets the name of the group of an item, or <see langword="null"/> without groups.</param>
/// <param name="GroupOrder">Compares the names of two groups, or <see langword="null"/> for the order of the language.</param>
/// <param name="Language">The language that puts the groups in order.</param>
/// <param name="Version">Another number asks for all items again, because something in them has changed.</param>
internal readonly record struct ItemsQuery<T>(Func<T, bool>? Filter, Comparison<T>? Order, Func<T, string>? Group, Comparison<string>? GroupOrder, CultureInfo? Language, int Version)
{
    /// <summary>Gets whether the list shows the items as they are.</summary>
    public bool IsEmpty => Filter is null && Order is null && Group is null;
}
