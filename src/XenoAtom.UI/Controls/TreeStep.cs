// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>One item on the way to another one in a tree, for <see cref="TreeView{T, TKey}.RevealAtAsync"/>.</summary>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <param name="Key">The key of the item.</param>
/// <param name="Place">
/// Where the item is among those beside it, counted from 0 in the order in which they are shown, or <see langword="null"/>. Items that come in pages need it, because the tree cannot know on which page an
/// item is. Where it comes from, such as a server, can say it.
/// </param>
public readonly record struct TreeStep<TKey>(TKey Key, int? Place)
    where TKey : notnull
{
    /// <summary>Gets where the item is among those beside it, counted from 0 in the order in which they are shown, or <see langword="null"/> when nobody knows.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The place is negative.</exception>
    public int? Place { get; init => field = Verify(value); } = Verify(Place);

    /// <summary>Initializes a new instance of the <see cref="TreeStep{TKey}"/> struct for an item that is here as soon as the one around it is open.</summary>
    /// <param name="key">The key of the item.</param>
    public TreeStep(TKey key) : this(key, null)
    {
    }

    private static int? Verify(int? place)
    {
        if (place is { } known)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(known, nameof(Place));
        }

        return place;
    }
}
