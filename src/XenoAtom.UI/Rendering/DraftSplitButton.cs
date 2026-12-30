// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Puts the two parts of a <see cref="SplitButton"/> beside each other as two frames.</summary>
public class DraftSplitButton : TimbreSplitButton
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftSplitButton Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawSeam(SplitButton control, DrawContext context)
    {
    }
}
