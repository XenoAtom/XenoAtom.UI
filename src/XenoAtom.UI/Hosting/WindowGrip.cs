// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>How the user holds a window that goes with the pointer, see <see cref="WindowRequest.Grip"/>.</summary>
/// <param name="Place">Which place of the window is below the pointer, in units.</param>
public readonly record struct WindowGrip(PointF64 Place)
{
    /// <summary>
    /// Gets whether the window is not seen now, because the user sees in another one where its content goes. It stays open: the system gives the moves of the pointer to the window in which the
    /// button went down, and that can be this one.
    /// </summary>
    public bool IsUnseen { get; init; }

    /// <summary>Gets whether the user has canceled. Then the window goes back to where it was when it was taken.</summary>
    public bool IsCanceled { get; init; }
}
