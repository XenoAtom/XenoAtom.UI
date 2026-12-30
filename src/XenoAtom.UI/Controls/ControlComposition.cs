// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Collections;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>
/// The visuals that a <see cref="ComposedRenderer{TControl}"/> has made for one control. It is the only visual directly below the control. The children of the
/// control stand in a <see cref="ControlPart"/> somewhere in it, and those that no part shows are not in the window.
/// </summary>
internal sealed class ControlComposition(ControlRenderer renderer, Control control) : Structure
{
    private bool _isBuilt;

    /// <summary>The children of the control, for the control itself.</summary>
    public UnsafeList<Visual> Parts = new();

    public ControlRenderer Renderer => renderer;

    internal override void UpdateContent()
    {
        if (!_isBuilt)
        {
            using var untracked = Run.Untracked();
            SetContent(renderer.BuildContent(control));
            _isBuilt = true;
        }
    }
}

/// <summary>The place of one child of a control among the visuals that a renderer has made.</summary>
internal sealed class ControlPart(Control control, Func<Visual?> find) : Structure
{
    public Control Control => control;

    internal override void UpdateContent()
    {
        // Also a function that reads nothing is asked again after a change of the control.
        _ = control.Children;
        var child = find();
        using var untracked = Run.Untracked();
        ShowPartOf(control, child);
    }
}
