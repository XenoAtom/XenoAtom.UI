// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The buttons at the end of a row. A row makes it when it shows them for the first time.</summary>
internal sealed class ActionStrip : Visual
{
    // Around the buttons of a strip that lies over what the row shows.
    private const double Edge = 1;

    private readonly ItemRow _row;
    private readonly OverflowRow _buttons;

    public ActionStrip(ItemRow row, OverflowRow buttons, object look)
    {
        (_row, _buttons, Look, Floats) = (row, buttons, look, row.LetsActionsFloat);
        FocusScope = FocusScope.Group;
        AddChild(buttons);
    }

    /// <summary>Gets what it was made for. With another one the row needs a new strip.</summary>
    public object Look { get; }

    /// <summary>Gets whether it lies over what the row shows, and so needs a ground of its own.</summary>
    private bool Floats { get; }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.ToolBar;

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (e is { Key: Key.Escape, Modifiers: KeyModifiers.None })
        {
            e.IsHandled = true;
            _row.Owner.Focus();
        }
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var edge = GetEdge(context.Round(Edge));
        return context.Measure(_buttons, context.Constraints.Deflate(edge)).Inflate(edge);
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
        => context.Arrange(_buttons, context.Bounds.Deflate(GetEdge(context.Round(Edge))), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        if (Floats)
        {
            context.Surface(context.Bounds, context.Theme.Sizes.ControlRadius, ThemeColor.Float, Relief.Float);
        }

        base.OnRender(context);
    }

    private InsetsF64 GetEdge(double edge) => Floats ? new InsetsF64(edge) : default;
}
