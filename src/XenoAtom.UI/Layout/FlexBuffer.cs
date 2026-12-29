// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Layout;

/// <summary>Memory for <see cref="FlexAllocator"/> during one run. It comes from the shared pool, so it costs nothing in the steady state.</summary>
internal ref struct FlexBuffer
{
    private PooledBuffer<FlexItem> _items;
    private PooledBuffer<double> _lengths;

    public FlexBuffer(int count)
    {
        _items.Rent(count);
        _lengths.Rent(count);
        Items = _items.Span;
        Lengths = _lengths.Span;
    }

    public Span<FlexItem> Items { get; }

    public Span<double> Lengths { get; }

    public void Dispose()
    {
        _items.Dispose();
        _lengths.Dispose();
    }
}
