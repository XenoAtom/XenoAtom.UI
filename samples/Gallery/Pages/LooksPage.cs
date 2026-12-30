// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Pages;

/// <summary>The seven ways of <c>doc/looks.md</c>. Each row has the same buttons, and a switch that gives them another look while the app runs.</summary>
internal static class LooksPage
{
    public static Visual Create()
    {
        var rows = new VStack { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
        rows.Add(Row("Another accent", "row.Use(theme.WithAccent(color))", static row => row.Use(Application.Current.Theme.WithAccent(Color.FromOklch(.74, .15, 152)))));
        rows.Add(Row("Another density", "row.Use(theme with { Density = Density.Touch })", static row => row.Use(Application.Current.Theme with { Density = Density.Touch })));
        rows.Add(Row("The numbers of a button", "row.Use(new ButtonStyle { Radius = 14 })", static row => row.Use(new ButtonStyle { Radius = 14 })));
        rows.Add(Row("One part of a button", "row.Use(new FlatButton())", static row => row.Use(new FlatButton())));
        rows.Add(Row("The drawing of a button", "row.Use(RailButton.Default)", static row => row.Use(RailButton.Default)));
        rows.Add(Row("A button made of visuals", "row.Use(BadgeButton.Default)", static row => row.Use(BadgeButton.Default)));
        rows.Add(Row("Everything", "row.Use(new DraftSkin())", static row => row.Use(new DraftSkin())));
        return rows;
    }

    private static Visual Row(string title, string code, Action<Visual> change)
    {
        var isChanged = new State<bool>(false);
        var text = new VStack(new TextBlock(title).Kind(TextKind.Subheading), new TextBlock(code).Kind(TextKind.Code).Color(ThemeColor.InkSoft)) { Spacing = 2, Grow = 1, VerticalAlignment = VerticalAlignment.Center };
        var use = new Button("Use it").Kind(ButtonKind.Quiet).Name($"Use it: {title}").IsChecked(() => isChanged.Value).Click(() => isChanged.Value = !isChanged.Value).VerticalAlignment(VerticalAlignment.Center);
        var buttons = new ComputedVisual(() =>
        {
            var row = new Plate(new HStack(new Button("Save").Primary(), new Button("Open")).Spacing(8)) { Padding = new InsetsF64(8), VerticalAlignment = VerticalAlignment.Center };
            if (isChanged.Value)
            {
                change(row);
            }

            return row;
        }).VerticalAlignment(VerticalAlignment.Center);

        // In less room, the switch and the buttons go below the text together.
        return new Plate(new WrapStack(
            text,
            new WrapStack(use, buttons) { Spacing = 12, LineSpacing = 4, VerticalAlignment = VerticalAlignment.Center })
        {
            Spacing = 12,
            LineSpacing = 4,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        })
        {
            Padding = new InsetsF64(16, 8, 8, 8),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        }.Use(FramePlate.Default);
    }

    /// <summary>A key without light and shade.</summary>
    private sealed class FlatButton : TimbreButton
    {
        protected override void DrawFace(Button control, DrawContext context)
            => context.Fill(context.Bounds, GetRadius(context), control.IsHovered ? ThemeColor.KeyHover : ThemeColor.Key);

        protected override ThemeColor GetInk(Button control) => ThemeColor.Ink;
    }

    /// <summary>An entry with a rail at its left.</summary>
    private sealed class RailButton : ControlRenderer<Button>
    {
        public static readonly RailButton Default = new();

        public override SizeHints Measure(Button control, MeasureContext context)
            => context.Content(control, new InsetsF64(12, 0), TextKind.Body).AtLeast(new SizeF64(0, context.Sizes.Control));

        public override void Render(Button control, DrawContext context)
        {
            context.Fill(RectF64.FromSize(control.IsRightToLeft ? context.Bounds.Right - 3 : 0, 0, 3, context.Bounds.Height), control.IsHovered ? ThemeColor.Accent : ThemeColor.Line);
            context.Content(control, ThemeColor.Ink);
        }
    }

    /// <summary>A dot and the content, each a visual of its own.</summary>
    private sealed class BadgeButton : ComposedRenderer<Button>
    {
        public static readonly BadgeButton Default = new();

        protected override Visual Build(Button button) => new HStack(
            new Icon().Data(() => button.IsHovered ? Icons.Ok : Icons.Target).Color(ThemeColor.AccentInk),
            Part(button, () => button.Content)).Spacing(6).Margin(new InsetsF64(8, 6));
    }
}
