// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;

namespace XenoAtom.UI.Layout;

/// <summary>Memory for <see cref="FlexAllocator"/> during one run. It comes from the shared pool, so it costs nothing in the steady state.</summary>
internal readonly ref struct FlexBuffer
{
    private readonly FlexItem[] _items;
    private readonly double[] _lengths;

    public FlexBuffer(int count)
    {
        _items = ArrayPool<FlexItem>.Shared.Rent(count);
        _lengths = ArrayPool<double>.Shared.Rent(count);
        Items = _items.AsSpan(0, count);
        Lengths = _lengths.AsSpan(0, count);
    }

    public Span<FlexItem> Items { get; }

    public Span<double> Lengths { get; }

    public void Dispose()
    {
        ArrayPool<FlexItem>.Shared.Return(_items);
        ArrayPool<double>.Shared.Return(_lengths);
    }
}
