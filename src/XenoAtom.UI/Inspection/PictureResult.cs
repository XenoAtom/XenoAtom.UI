// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;

namespace XenoAtom.UI.Inspection;

/// <summary>A picture of a window or of a part of it, and what is needed to find a place in it.</summary>
public sealed class PictureResult
{
    internal PictureResult(PictureStatus status) => Status = status;

    /// <summary>Gets whether there is a picture.</summary>
    public PictureStatus Status { get; }

    /// <summary>Gets whether there is a picture.</summary>
    [MemberNotNullWhen(true, nameof(Bitmap))]
    public bool IsReady => Bitmap is not null;

    /// <summary>Gets the picture, or <see langword="null"/> when <see cref="Status"/> is not <see cref="PictureStatus.Ready"/>.</summary>
    public Bitmap? Bitmap { get; internal init; }

    /// <summary>Gets the window.</summary>
    public NodeRef Window { get; internal init; }

    /// <summary>Gets the number of the scene that the picture shows. See <see cref="SnapshotWindow.Scene"/>.</summary>
    public long Scene { get; internal init; }

    /// <summary>Gets the place in the window of the top left corner of the picture. A place in the window is this and the pixels divided by <see cref="Scale"/>.</summary>
    public PointF64 Origin { get; internal init; }

    /// <summary>Gets the pixels in one unit.</summary>
    public double Scale { get; internal init; }

    /// <summary>Gets whether a part of the target, or of the region, cannot be seen, because it is outside of the window or cut off by something around it.</summary>
    public bool IsCut { get; internal init; }

    /// <summary>
    /// Gets the topmost popup or dialog that lies over what was asked for, or none. It is in the picture. A dialog counts everywhere, because nothing behind
    /// it can be used.
    /// </summary>
    public NodeRef CoveredBy { get; internal init; }
}
