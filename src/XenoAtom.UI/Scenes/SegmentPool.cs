// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Collections;

namespace XenoAtom.UI.Scenes;

/// <summary>Segments that can be used again. Only the UI thread uses it.</summary>
internal sealed class SegmentPool
{
    private const int MinFree = 32;

    private UnsafeList<Segment> _free = new();
    private int _used;

    /// <summary>Gets an empty segment. The caller has to release it.</summary>
    public Segment Rent()
    {
        var segment = _free.Count > 0 ? _free.Pop() : new Segment(this);
        segment.AddUse();
        _used++;
        return segment;
    }

    public void Return(Segment segment)
    {
        _used--;

        // As many as are in use can all be needed again, such as for another theme. More are left to the garbage collector: a window that was full of
        // text once must not keep its memory.
        if (_free.Count < Math.Max(MinFree, _used))
        {
            _free.Push(segment);
        }
    }
}
