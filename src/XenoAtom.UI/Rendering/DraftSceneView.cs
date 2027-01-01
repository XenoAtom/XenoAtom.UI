// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the scene of an engine, and a line around the place when there is none.</summary>
public class DraftSceneView : TimbreSceneView
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftSceneView Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawPlace(SceneView control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(context.Bounds, 0, 1, ThemeColor.Line);
    }
}
