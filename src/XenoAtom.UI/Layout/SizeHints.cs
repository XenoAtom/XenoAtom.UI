// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>What a visual answers when somebody asks for its size.</summary>
public readonly record struct SizeHints
{
    /// <summary>Creates an answer without a text.</summary>
    /// <param name="natural">The size that shows everything.</param>
    public SizeHints(SizeF64 natural) => Natural = natural;

    /// <summary>Gets the size that shows everything, within the constraints.</summary>
    public SizeF64 Natural { get; init; }

    /// <summary>Gets the distance from the upper edge to the line on which the first text stands, or <see langword="null"/> without a text.</summary>
    public double? Baseline { get; init; }

    /// <summary>Adds something to each side.</summary>
    /// <param name="insets">What to add.</param>
    /// <returns>The larger size.</returns>
    public SizeHints Inflate(InsetsF64 insets) => new()
    {
        Natural = new SizeF64(Math.Max(0, Natural.Width + insets.Size.Width), Math.Max(0, Natural.Height + insets.Size.Height)),
        Baseline = Baseline + insets.Top,
    };

    /// <summary>Makes the size at least as large as another one. What was there stays in the middle of the height.</summary>
    /// <param name="size">The smallest size.</param>
    /// <returns>The size.</returns>
    public SizeHints AtLeast(SizeF64 size) => new()
    {
        Natural = new SizeF64(Math.Max(Natural.Width, size.Width), Math.Max(Natural.Height, size.Height)),
        Baseline = Baseline + (Math.Max(0, size.Height - Natural.Height) / 2),
    };
}
