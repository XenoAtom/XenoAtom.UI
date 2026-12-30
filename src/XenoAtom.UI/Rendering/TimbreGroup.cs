// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a group with an engraved title and a line beside it. There is no box: a group stands on a plate, which is one already.</summary>
public class TimbreGroup : ControlRenderer<Group>
{
    // Between the title and the line beside it, and between the title and the content.
    private const double Gap = 8;

    /// <summary>Gets the renderer.</summary>
    public static TimbreGroup Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Group control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var padding = GetPadding(control, context);
        var content = control.Content is { } child ? context.Measure(child, context.Constraints.Deflate(padding)).Inflate(padding) : new SizeHints(padding.Size);
        if (!HasTitle(control))
        {
            return content;
        }

        // A title that is too long is cut, so it does not make the group wider than its content can be.
        var title = context.Measure(control.Label, new LayoutConstraints(Math.Max(0, context.Constraints.MaxWidth - GetTitleSide(context)), double.PositiveInfinity), TextKind.Overline).Natural.Width + GetTitleSide(context);
        return content with { Natural = new SizeF64(Math.Max(content.Natural.Width, title), content.Natural.Height), Baseline = null };
    }

    /// <inheritdoc/>
    public override void Arrange(Group control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        if (HasTitle(control))
        {
            context.Arrange(control.Label, GetTitlePlace(control, context));
        }

        if (control.Content is { } content)
        {
            context.Arrange(content, bounds.Deflate(GetPadding(control, context)), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    /// <inheritdoc/>
    public override void Render(Group control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        if (HasTitle(control))
        {
            context.Draw(control.Label, GetInk(control));
        }

        if (control.Content is { } content)
        {
            context.Draw(content);
        }
    }

    /// <summary>Draws the line beside the title.</summary>
    /// <param name="control">The group.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(Group control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!HasTitle(control))
        {
            return;
        }

        var (bounds, label) = (context.Bounds, control.Label);
        var (left, right) = control.IsRightToLeft ? (0, label.Position.X - Gap) : (label.Position.X + label.Size.Width + Gap, bounds.Right);
        if (right > left)
        {
            var top = label.Position.Y + Math.Floor(label.Size.Height / 2);
            context.Fill(new RectF64(left, top, right, top + 1), ThemeColor.Line);
        }
    }

    /// <summary>Gets the color of the title.</summary>
    /// <param name="control">The group.</param>
    /// <returns>The color.</returns>
    protected virtual ThemeColor GetInk(Group control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff;
    }

    /// <summary>Gets whether a group has a title to draw.</summary>
    /// <param name="control">The group.</param>
    /// <returns>Whether there is one.</returns>
    protected static bool HasTitle(Group control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return !string.IsNullOrEmpty(control.Title);
    }

    /// <summary>Gets the space around the content.</summary>
    private protected virtual InsetsF64 GetPadding(Group control, ThemeSizes sizes) => new(0, HasTitle(control) ? sizes.GetText(TextKind.Overline).LineHeight + Gap : 0, 0, 0);

    /// <summary>Gets the space at the left side of the title.</summary>
    private protected virtual double TitleLeft => 0;

    private InsetsF64 GetPadding(Group control, MeasureContext context) => context.Round(GetPadding(control, context.Sizes));

    private InsetsF64 GetPadding(Group control, ArrangeContext context) => context.Round(GetPadding(control, context.Sizes));

    private double GetTitleSide(MeasureContext context) => 2 * context.Round(TitleLeft);

    private RectF64 GetTitlePlace(Group control, ArrangeContext context)
    {
        var left = context.Round(TitleLeft);
        return new RectF64(left, 0, Math.Max(left, context.Bounds.Right - left), context.Sizes.GetText(TextKind.Overline).LineHeight);
    }
}
