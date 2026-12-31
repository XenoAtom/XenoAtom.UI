// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>Where the selected node is, how large it wants to be, and what keeps somebody from seeing or using it.</summary>
internal static class LayoutView
{
    // What a developer has set and what decides about the place. The margin and the padding are in the picture of the box.
    private static readonly string[] s_names = ["Width", "Height", "MinWidth", "MinHeight", "MaxWidth", "MaxHeight", "HorizontalAlignment", "VerticalAlignment"];

    public static Visual Create(InspectorSession session)
    {
        var lines = new VStack { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
        lines.Add(CreateBox(session).IsVisible(() => !session.IsRecorded));
        Add("Turned off by", static details => details.DisabledBy is { } node ? $"[{node}]" : null, ThemeColor.Caution);
        Add("Covered by", static details => details.CoveredBy is { } node ? $"[{node}]" : null, ThemeColor.Caution);
        Add("Text", static details => details.IsCutOff ? "A part of it is not shown: there is no room for it" : null, ThemeColor.Caution);
        Add("Type", static details => details.FullType);
        Add("Place", static details => TreeLook.GetPlace(details.Node.Bounds));
        Add("Visible part", static details => double.IsNaN(details.WantedWidth) ? null : details.VisibleBounds is { Width: > 0, Height: > 0 } box ? TreeLook.GetPlace(box) : "Nothing of it can be seen");
        Add("Wants", static details => double.IsNaN(details.WantedWidth) ? null : $"{TreeLook.GetSize(details.WantedWidth, details.WantedHeight)} with its margin");
        foreach (var name in s_names)
        {
            Add(name, details => Find(details, name) is { } value && value is not ("NaN" or "Auto" or "Infinity" or "0") ? value : null);
        }

        Add("Drawn by", static details => details.Renderer);
        Add("Theme", static details => details.Theme.Length > 0 ? details.Theme : null);
        return new ScrollViewer(lines);

        void Add(string name, Func<DetailPage, string?> get, ThemeColor? sign = null)
        {
            var value = new Computed<string?>(() => session.Details is { } details ? get(details) : null);
            var row = new HStack(
                new TextBlock(name) { Color = ThemeColor.InkSoft }.Width(() => 130 * Application.Current.Theme.TextScale),
                NodeText.Create(session, () => value.Value ?? "").Grow(1)) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch };
            lines.Add((sign is { } color ? new Tinted(row, color, Tinted.Strong) { Padding = new InsetsF64(8, 5), HorizontalAlignment = HorizontalAlignment.Stretch } : (Visual)row).IsVisible(() => value.Value is not null));
        }
    }

    /// <summary>The margin around the node, its padding and what is in it, each with its numbers at the sides.</summary>
    private static Tinted CreateBox(InspectorSession session)
    {
        var margin = new Computed<InsetsF64>(() => GetInsets(session.Details, "Margin"));
        var padding = new Computed<InsetsF64>(() => GetInsets(session.Details, "Padding"));
        var size = new TextBlock(() => session.Details is { Node.Bounds: var box } ? TreeLook.GetSize(Math.Max(0, box.Width - padding.Value.Left - padding.Value.Right), Math.Max(0, box.Height - padding.Value.Top - padding.Value.Bottom)) : "")
            { Kind = TextKind.Readout, Wrapping = Drawing.Text.TextWrapping.NoWrap, HorizontalAlignment = HorizontalAlignment.Center };
        var content = new Tinted(size, ThemeColor.Chart1, .28) { Radius = 4, Padding = new InsetsF64(10, 14), HorizontalAlignment = HorizontalAlignment.Stretch };
        return CreateRing("Margin", ThemeColor.Chart2, margin, CreateRing("Padding", ThemeColor.Chart6, padding, content)).MaxWidth(460).HorizontalAlignment(HorizontalAlignment.Center).Margin(new InsetsF64(0, 4, 0, 8));

        static Tinted CreateRing(string name, ThemeColor color, Computed<InsetsF64> insets, Visual inner) => new(new EdgeLayout()
            .Top(new ZStack(
                new TextBlock(name) { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft },
                Number(() => insets.Value.Top).HorizontalAlignment(HorizontalAlignment.Center)) { HorizontalAlignment = HorizontalAlignment.Stretch })
            .Bottom(Number(() => insets.Value.Bottom).HorizontalAlignment(HorizontalAlignment.Center))
            .Left(Number(() => insets.Value.Left).VerticalAlignment(VerticalAlignment.Center).MinWidth(26))
            .Right(Number(() => insets.Value.Right).VerticalAlignment(VerticalAlignment.Center).MinWidth(26))
            .Center(inner), color, .22) { Radius = 6, Padding = new InsetsF64(8, 5) };

        static TextBlock Number(Func<double> get) => new TextBlock(() => get() is var number && number == 0 ? "–" : TreeLook.GetNumber(number)) { Kind = TextKind.Numeric };
    }

    private static string? Find(DetailPage? details, string name) => details?.Properties.FirstOrDefault(property => property.Name == name) is { IsSecret: false, Value: { } value } ? value : null;

    /// <summary>Reads four numbers as the app writes them, or none.</summary>
    private static InsetsF64 GetInsets(DetailPage? details, string name)
    {
        var parts = Find(details, name)?.Split(',') ?? [];
        var numbers = new double[4];
        for (var i = 0; i < 4; i++)
        {
            if (parts.Length != 4 || !double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i]))
            {
                return default;
            }
        }

        return new InsetsF64(numbers[0], numbers[1], numbers[2], numbers[3]);
    }
}
