// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Packing;

/// <summary>What somebody takes along.</summary>
public sealed partial class PackingItem(string name)
{
    public string Name { get; } = name;

    [Bindable]
    public partial bool IsPacked { get; set; }
}

/// <summary>All that has to go into the bag.</summary>
public sealed class PackingList
{
    public PackingList(params ReadOnlySpan<string> names)
    {
        foreach (var name in names)
        {
            Items.Add(new PackingItem(name));
        }
    }

    public BindableList<PackingItem> Items { get; } = [];

    public int PackedCount => Items.Count(static item => item.IsPacked);
}
