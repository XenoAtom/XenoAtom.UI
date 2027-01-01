// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;

namespace XenoAtom.UI.Controls;

/// <summary>A place for something in a tree: in which item it is, and where among those that are in it.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <remarks>A <see cref="TreeView{T, TKey}"/> gives it to the app while somebody drags something over the rows.</remarks>
public readonly record struct TreePlace<T>
{
    internal TreePlace(bool hasParent, T? parent, int index) => (HasParent, Parent, Index) = (hasParent, parent, index);

    /// <summary>Gets whether the place is in an item. Without one it is among the items that are in no other one.</summary>
    [MemberNotNullWhen(true, nameof(Parent))]
    public bool HasParent { get; }

    /// <summary>Gets the item in which the place is, when there is one.</summary>
    public T? Parent { get; }

    /// <summary>
    /// Gets before which item of the list it is, counted from 0. The end of the list has the number of its items. It counts all items, also those that the user moves. As long as nobody
    /// has read what is in the <see cref="Parent"/>, it is 0.
    /// </summary>
    public int Index { get; }
}
