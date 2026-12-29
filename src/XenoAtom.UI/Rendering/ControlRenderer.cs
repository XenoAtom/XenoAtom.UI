// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>How a type of control looks. Derive from <see cref="ControlRenderer{TControl}"/>.</summary>
public abstract class ControlRenderer
{
    private protected ControlRenderer()
    {
    }

    internal abstract Type ControlType { get; }

    internal abstract bool Accepts(Control control);

    internal abstract SizeHints MeasureControl(Control control, MeasureContext context);

    internal abstract void ArrangeControl(Control control, ArrangeContext context);

    internal abstract void RenderControl(Control control, DrawContext context, bool showsFocus);
}

/// <summary>
/// How a type of control looks: its size and its drawing. The control keeps its properties, its states, its keys and its place in the
/// tree of a screen reader, so another renderer can never break them.
/// </summary>
/// <typeparam name="TControl">The type of control.</typeparam>
/// <remarks>
/// <para>One instance serves all controls. It has no fields for one of them.</para>
/// <para>What it reads says when it runs again. It must not write: a write to a property throws.</para>
/// <code>
/// sealed class RailButton : ControlRenderer&lt;Button&gt;
/// {
///     public static readonly RailButton Default = new();
///
///     public override void Render(Button button, DrawContext context)
///     {
///         var bounds = context.Bounds;
///         context.Fill(bounds, button.IsPressed ? ThemeColor.KeyDown : ThemeColor.Plate);
///         context.Fill(bounds with { Right = 3 }, button.IsHovered ? ThemeColor.Accent : ThemeColor.Line);
///         context.Content(button, button.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
///     }
/// }
///
/// toolbar.Use(RailButton.Default);
/// </code>
/// </remarks>
public abstract class ControlRenderer<TControl> : ControlRenderer
    where TControl : Control
{
    /// <summary>Initializes a new instance of the <see cref="ControlRenderer{TControl}"/> class.</summary>
    protected ControlRenderer()
    {
    }

    internal sealed override Type ControlType => typeof(TControl);

    /// <summary>Says how large the control wants to be, without its margin.</summary>
    /// <param name="control">The control.</param>
    /// <param name="context">The room that there is, and the sizes of the theme.</param>
    /// <returns>The size. By default the one of the content with the usual space at both sides, and at least the height of a control.</returns>
    public virtual SizeHints Measure(TControl control, MeasureContext context)
    {
        var content = context.Content(control, new InsetsF64(context.Sizes.ControlPadding, 0), TextKind.Label);
        return content.AtLeast(new SizeF64(0, Math.Max(context.Sizes.Control, context.MinSize.Height)));
    }

    /// <summary>Gives what is in the control its place.</summary>
    /// <param name="control">The control.</param>
    /// <param name="context">The size that the control has got.</param>
    /// <remarks>By default the content is in the middle.</remarks>
    public virtual void Arrange(TControl control, ArrangeContext context)
    {
        foreach (var child in control.Children)
        {
            context.Arrange(child, context.Bounds, HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }

    /// <summary>Draws the control. Call <see cref="DrawContext.Content"/> for what is in it.</summary>
    /// <param name="control">The control.</param>
    /// <param name="context">What it draws with.</param>
    public abstract void Render(TControl control, DrawContext context);

    /// <summary>
    /// Draws on top of the control that it has the keyboard. The framework calls it, so no renderer can forget it. Override it to show
    /// this in another way.
    /// </summary>
    /// <param name="control">The control.</param>
    /// <param name="context">What it draws with.</param>
    public virtual void RenderFocus(TControl control, DrawContext context)
        => context.Outline(context.Bounds.Inflate(3.5), context.Theme.Sizes.ControlRadius + 3.5, 2, ThemeColor.Accent);

    internal sealed override bool Accepts(Control control) => control is TControl;

    internal sealed override SizeHints MeasureControl(Control control, MeasureContext context) => Measure((TControl)control, context);

    internal sealed override void ArrangeControl(Control control, ArrangeContext context) => Arrange((TControl)control, context);

    internal sealed override void RenderControl(Control control, DrawContext context, bool showsFocus)
    {
        Render((TControl)control, context);
        if (showsFocus)
        {
            RenderFocus((TControl)control, context);
        }
    }
}
