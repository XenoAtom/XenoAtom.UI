// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.Reactive;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Says in the place of a scene why there is none.</summary>
internal sealed class SceneNotice : Structure
{
    public SceneNotice(SceneView view, Exception? error)
    {
        SetContent(new SceneNoticeLines(
            new TextBlock { Kind = TextKind.Subheading, TextAlign = TextAlign.Center, HorizontalAlignment = HorizontalAlignment.Center }.Text(() => error is null ? UIStrings.Of(view).SceneIsNotSupported : UIStrings.Of(view).SceneHasFailed),
            new TextBlock { Color = ThemeColor.InkSoft, TextAlign = TextAlign.Center, HorizontalAlignment = HorizontalAlignment.Center }.Text(() => error?.Message ?? UIStrings.Of(view).SceneNeedsGraphics),
            error is null ? null : new Button(new TextBlock { Wrapping = TextWrapping.NoWrap, MaxLines = 1 }.Text(() => UIStrings.Of(view).TryAgain)) { HorizontalAlignment = HorizontalAlignment.Center }.Click(view.Retry)));
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Group;

    internal override void UpdateContent()
    {
    }
}

/// <summary>A title, a text and a button below each other. Without room for all, first the text goes and then the title, so that the keyboard never goes to a button that nobody sees.</summary>
internal sealed partial class SceneNoticeLines : Panel
{
    private const double Spacing = 8;

    private readonly Visual _title;
    private readonly Visual _text;
    private readonly Visual? _button;

    public SceneNoticeLines(Visual title, Visual text, Visual? button)
    {
        (_title, _text, _button) = (title, text, button);
        HorizontalAlignment = HorizontalAlignment.Center;
        AddChild(title);
        AddChild(text);
        if (button is not null)
        {
            AddChild(button);
        }
    }

    // The layout decides both.
    [Bindable(Kind = PropertyKind.Picture)]
    private partial bool HasTitle { get; set; } = true;

    [Bindable(Kind = PropertyKind.Picture)]
    private partial bool HasText { get; set; } = true;

    /// <inheritdoc/>
    internal override bool ShowsChild(Visual child) => ReferenceEquals(child, _text) ? HasText : !ReferenceEquals(child, _title) || HasTitle;

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var hints = StackLayout.Measure(context, Children, Spacing, isVertical: true);
        var least = context.Measure(_button ?? _title, new LayoutConstraints(context.Constraints.MaxWidth, double.PositiveInfinity)).Natural.Height;
        return hints with { Min = new SizeF64(hints.Min.Width, Math.Min(least, hints.Natural.Height)), ShrinkY = 1 };
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        _ = Children;
        var (bounds, spacing) = (context.Bounds, context.Round(Spacing));
        var (title, text, button) = (GetHeight(context, _title), GetHeight(context, _text), _button is null ? 0 : GetHeight(context, _button));
        var least = _button is null ? title : button;
        HasTitle = _button is null || title + spacing + button <= bounds.Height + .01;
        HasText = HasTitle && title + spacing + text + (_button is null ? 0 : spacing + button) <= bounds.Height + .01;
        var height = HasText ? title + spacing + text + (_button is null ? 0 : spacing + button) : HasTitle && _button is not null ? title + spacing + button : least;
        var top = context.Round(Math.Max(0, (bounds.Height - height) / 2));
        Place(context, _title, HasTitle ? title : 0, ref top, spacing);
        Place(context, _text, HasText ? text : 0, ref top, spacing);
        if (_button is not null)
        {
            Place(context, _button, button, ref top, spacing);
        }

        static double GetHeight(ArrangeContext context, Visual child) => context.Measure(child, new LayoutConstraints(context.Bounds.Width, double.PositiveInfinity)).Natural.Height;

        static void Place(ArrangeContext context, Visual child, double height, ref double top, double spacing)
        {
            context.Arrange(child, height > 0 ? new RectF64(0, top, context.Bounds.Width, top + height) : default, HorizontalAlignment.Center, VerticalAlignment.Stretch);
            top += height > 0 ? height + spacing : 0;
        }
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        foreach (var child in Children)
        {
            if (ShowsChild(child))
            {
                context.Draw(child);
            }
        }
    }
}
