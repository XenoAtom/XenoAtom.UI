// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Testing;

/// <summary>How a test takes a picture: how large, with how much around the control, and of which part of the window.</summary>
public sealed record CaptureOptions
{
    /// <summary>Gets the pixels in one unit, or 0 for those of the window. A larger one shows the details.</summary>
    public double Scale { get; init; }

    /// <summary>
    /// Gets the room around a control, in units, or <see langword="null"/> for <see cref="PictureRequest.DefaultPadding"/>. The mark of the focus is in it.
    /// A window and a <see cref="Region"/> have none by default.
    /// </summary>
    public double? Padding { get; init; }

    /// <summary>Gets the part of the window, in its units, or <see langword="null"/> for all.</summary>
    public RectF64? Region { get; init; }

    /// <summary>
    /// Gets whether the picture shows what is in a secret, such as a password. By default it is covered, so that no file of a test contains it. A test of how
    /// such a control looks needs this, with a value that is no secret.
    /// </summary>
    public bool ShowSecrets { get; init; }

    /// <summary>
    /// Gets the places that a comparison must not see, such as one that shows the time, in units of the window. They get one color. The picture keeps its
    /// size, so another size is still a difference.
    /// </summary>
    public ImmutableArray<RectF64> Masks { get => field.IsDefault ? [] : field; init; }
}
