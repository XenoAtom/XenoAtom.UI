// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Testing;

/// <summary>How many bytes an application with two threads has allocated for an action. A test expects 0 for what happens in each frame.</summary>
/// <param name="UIThread">The bytes of events, handlers, layout and recording.</param>
/// <param name="WindowThread">The bytes of scrolling, motion and frames.</param>
public readonly record struct ThreadAllocations(long UIThread, long WindowThread)
{
    /// <summary>Gets the bytes of both.</summary>
    public long Total => UIThread + WindowThread;
}
