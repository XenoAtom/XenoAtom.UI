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

    /// <summary>Gets whether it makes visuals for each control, see <see cref="ComposedRenderer{TControl}"/>.</summary>
    internal virtual bool IsComposed => false;

    /// <summary>Makes the place for the visuals of a control, or returns <see langword="null"/> when it makes none.</summary>
    internal virtual ControlComposition? Compose(Control control) => null;

    /// <summary>Makes the visuals of a control.</summary>
    internal virtual Visual? BuildContent(Control control) => null;

    /// <summary>Creates what calls <see cref="Control.Compose"/> later. Only a composed renderer does, so an app without one has none of this code.</summary>
    internal virtual Phases.ComposeRun CreateComposeRun(Control control) => throw new System.Diagnostics.UnreachableException();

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
/// <para>One instance serves all controls. It has no fields for one of them: see <see cref="Keep{T}"/>.</para>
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
///         context.Fill(RectF64.FromSize(bounds.Left, bounds.Top, 3, bounds.Height), button.IsHovered ? ThemeColor.Accent : ThemeColor.Line);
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
        foreach (var child in control.PlacedChildren)
        {
            context.Arrange(child, context.Bounds, HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }

    /// <summary>Gets all visuals in a control, so that a renderer of a library or an app can measure, place and draw each of them, also those for which the control has no property.</summary>
    /// <param name="control">The control.</param>
    /// <returns>The visuals in their order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="control"/> is <see langword="null"/>.</exception>
    protected static ReadOnlySpan<Visual> GetChildren(TControl control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.PlacedChildren;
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
    protected virtual void DrawFocus(TControl control, DrawContext context)
        => context.FocusRing(context.Bounds, context.Theme.Sizes.ControlRadius);

    /// <summary>
    /// Gets something that this renderer keeps for a control, such as a shaped text, so that it does not make it again for each picture.
    /// </summary>
    /// <typeparam name="T">What is kept. A control has one for its renderer, so a renderer with several of them makes a class for all.</typeparam>
    /// <param name="control">The control.</param>
    /// <param name="create">Makes it the first time, and after it was dropped. Use a <see langword="static"/> function, which costs nothing.</param>
    /// <returns>What is kept.</returns>
    /// <remarks>
    /// <para>
    /// It is dropped when the control gets another renderer and when it leaves its window, and disposed when it is <see cref="IDisposable"/>. So it can only be
    /// something that can be made again from what the control says.
    /// </para>
    /// <para>
    /// A change of it does not let anything run again. Read the properties of the control each time, and compare them with those for which it was made. What is made of a
    /// secret, such as the text of a password, is a secret too: do not keep it.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="control"/> or <paramref name="create"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    protected T Keep<T>(TControl control, Func<T> create)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(create);
        control.VerifyAccess();
        return control.GetKept(this, create);
    }

    internal sealed override bool Accepts(Control control) => control is TControl;

    internal sealed override SizeHints MeasureControl(Control control, MeasureContext context) => Measure((TControl)control, context);

    internal sealed override void ArrangeControl(Control control, ArrangeContext context) => Arrange((TControl)control, context);

    internal sealed override void RenderControl(Control control, DrawContext context, bool showsFocus)
    {
        Render((TControl)control, context);
        if (showsFocus)
        {
            DrawFocus((TControl)control, context);
        }
    }
}
