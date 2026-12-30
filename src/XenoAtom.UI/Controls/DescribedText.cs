// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The label of a control such as a switch, with a quiet line below it that says more. A screen reader says the first one as the name, and the second one as the help.</summary>
internal sealed class DescribedText : Visual
{
    private readonly TextBlock _text;
    private readonly TextBlock _description;

    public DescribedText(string text, string description)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(description);
        AddChild(_text = new TextBlock(text));
        AddChild(_description = new TextBlock(description) { Kind = TextKind.BodySmall });
    }

    /// <summary>Gives the texts to the control around.</summary>
    public new void Describe(ref Semantics semantics) => (semantics.Name, semantics.Help) = (_text.Text, _description.Text);

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var (text, description) = (context.Measure(_text, context.Constraints), context.Measure(_description, context.Constraints));
        return new SizeHints
        {
            Min = Stack(text.Min, description.Min),
            Natural = Stack(text.Natural, description.Natural),
            ShrinkX = 1,
            Baseline = text.Baseline,
        };

        static SizeF64 Stack(SizeF64 one, SizeF64 other) => new(Math.Max(one.Width, other.Width), one.Height + other.Height);
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var bounds = context.Bounds;
        var height = context.Measure(_text, new LayoutConstraints(bounds.Size)).Natural.Height;
        context.Arrange(_text, RectF64.FromSize(0, 0, bounds.Width, height));
        context.Arrange(_description, new RectF64(0, height, bounds.Width, Math.Max(height, bounds.Height)));
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        context.Draw(_text);
        context.Draw(_description, IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff);
    }
}
