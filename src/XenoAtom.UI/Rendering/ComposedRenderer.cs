// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// How a type of control looks, made of other visuals: for a look that is more an arrangement of things than a drawing. It needs no knowledge of measuring and
/// drawing.
/// </summary>
/// <typeparam name="TControl">The type of control.</typeparam>
/// <remarks>
/// <para>
/// The control stays one control: its keys, its focus, its place in the tree of a screen reader. The visuals of <see cref="Build"/> are only its picture. They take no
/// pointer and no keyboard, and nobody hears of them, also when one of them is a button. What the control has itself, such as the content of a button,
/// stands in a <see cref="Part"/> and stays what it is.
/// </para>
/// <para>
/// The visuals look as all others do there. Only this renderer does not draw them too: a button in the picture of a button has the look that it has without this
/// renderer.
/// </para>
/// <para>Each control costs as much as its visuals. For many small ones, a renderer that draws is better.</para>
/// <code>
/// sealed class BadgeButton : ComposedRenderer&lt;Button&gt;
/// {
///     public static readonly BadgeButton Default = new();
///
///     protected override Visual Build(Button button) => new HStack(
///         new Dot().Bind(static dot => dot.IsLit, () => button.IsHovered),
///         Part(button, () => button.Content)) { Spacing = 6, Margin = new InsetsF64(8, 4) };
/// }
/// </code>
/// </remarks>
public abstract class ComposedRenderer<TControl> : ControlRenderer<TControl>
    where TControl : Control
{
    /// <summary>Initializes a new instance of the <see cref="ComposedRenderer{TControl}"/> class.</summary>
    protected ComposedRenderer()
    {
    }

    /// <summary>Makes the visuals of a control. It runs once for each control, and again when the control comes back to this renderer.</summary>
    /// <param name="control">The control.</param>
    /// <returns>The visual with all others in it.</returns>
    /// <remarks>
    /// A property of the control that it reads here does not count when it changes later. Read it in a function, as in
    /// <c>new TextBlock(() => button.IsPressed ? "Down" : "Up")</c>.
    /// </remarks>
    protected abstract Visual Build(TControl control);

    /// <summary>Makes the place in which something stands that the control has itself, such as <c>Part(button, () => button.Content)</c>.</summary>
    /// <param name="control">The control.</param>
    /// <param name="find">Finds the visual. It runs again when the control gets another one, and can return <see langword="null"/>.</param>
    /// <returns>A visual for the result of <see cref="Build"/>. Without a content it takes no room.</returns>
    /// <remarks>What stands in no part is not in the window. What two parts want is in the one that has asked last.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="control"/> or <paramref name="find"/> is <see langword="null"/>.</exception>
    protected static Visual Part(TControl control, Func<Visual?> find)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(find);
        return new ControlPart(control, find);
    }

    /// <inheritdoc/>
    /// <remarks>By default the size of the visuals, whose texts are those of a label.</remarks>
    public override SizeHints Measure(TControl control, MeasureContext context) => context.Content(control, default, TextKind.Label);

    /// <inheritdoc/>
    /// <remarks>By default the visuals fill the control.</remarks>
    public override void Arrange(TControl control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        foreach (var child in control.PlacedChildren)
        {
            context.Arrange(child, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    /// <inheritdoc/>
    /// <remarks>By default only the visuals. Override it to draw something behind or above them.</remarks>
    public override void Render(TControl control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Content(control, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
    }

    internal sealed override bool IsComposed => true;

    internal sealed override ControlComposition Compose(Control control) => control.IsComposable
        ? new ControlComposition(this, control)
        : throw new NotSupportedException($"{control} cannot be made of other visuals, because it moves its parts itself. Use a {nameof(ControlRenderer)}<{control.GetType().Name}>.");

    internal sealed override Phases.ComposeRun CreateComposeRun(Control control) => new(control);

    internal sealed override Visual BuildContent(Control control)
        => Build((TControl)control) ?? throw new InvalidOperationException($"{GetType()}.{nameof(Build)} has returned nothing.");
}
