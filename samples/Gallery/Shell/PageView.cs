// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Shell;

/// <summary>Shows a page: what it is about, the control to try, its forms, its sample and its keys.</summary>
internal static class PageView
{
    public static Visual Create(GalleryPage page, Shelf shelf)
    {
        var content = new VStack(
            new VStack(
                new TextBlock(page.Name).Kind(TextKind.Headline),
                new TextBlock(page.Summary).Kind(TextKind.BodyLarge).Color(ThemeColor.InkSoft).MaxWidth(560)).Spacing(6))
        {
            Spacing = 28,
            Padding = new InsetsF64(36, 30, 36, 40),
            MaxWidth = 860,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        if (page.Body is { } body)
        {
            content.Add(body(shelf).HorizontalAlignment(HorizontalAlignment.Stretch));
        }

        if (page.Stage is { } createStage)
        {
            content.Add(CreateStage(createStage()));
        }

        foreach (var example in page.Examples)
        {
            content.Add(Section(example.Title, example.Text, example.Create()));
        }

        if (page.Sample is { } sample)
        {
            content.Add(Section("In code", null, new VStack(
                new Plate(sample.Create()).Padding(20).HorizontalAlignment(HorizontalAlignment.Stretch).Use(FramePlate.Default),
                CodeView.Create(sample.File)).Spacing(8).HorizontalAlignment(HorizontalAlignment.Stretch)));
        }

        if (page.Keys.Length > 0)
        {
            content.Add(Section("Keys", null, CreateKeys(page.Keys)));
        }

        if (page.Doc is { } doc)
        {
            content.Add(new TextBlock($"More in {doc}").Kind(TextKind.Caption).Color(ThemeColor.InkFaint).IsSelectable(true));
        }

        return content;
    }

    /// <summary>Creates a heading with something below it.</summary>
    public static Visual Section(string title, string? text, Visual content)
    {
        var heading = new VStack(new TextBlock(title).Kind(TextKind.Heading)).Spacing(2);
        if (text is not null)
        {
            heading.Add(new TextBlock(text).Color(ThemeColor.InkSoft).MaxWidth(560));
        }

        return new VStack(heading, content).Spacing(12).HorizontalAlignment(HorizontalAlignment.Stretch);
    }

    private static Visual CreateStage(Stage stage)
    {
        var parts = new VStack(new ZStack(stage.Control.HorizontalAlignment(HorizontalAlignment.Center).VerticalAlignment(VerticalAlignment.Center))
        {
            Padding = new InsetsF64(24, 36),
            MinHeight = 120,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        }).HorizontalAlignment(HorizontalAlignment.Stretch);
        if (stage.Knobs.Length > 0)
        {
            var table = new Grid { ColumnSpacing = 24, RowSpacing = 6, Padding = new InsetsF64(16, 12), HorizontalAlignment = HorizontalAlignment.Stretch }.Columns(Track.Auto, Track.Share(1));
            for (var i = 0; i < stage.Knobs.Length; i++)
            {
                table.Cell(i, 0, new TextBlock(stage.Knobs[i].Name).Kind(TextKind.Code).Color(ThemeColor.InkSoft).VerticalAlignment(VerticalAlignment.Center)).Cell(i, 1, stage.Knobs[i].Editor);
            }

            parts.Add(new Rule());
            parts.Add(table);
        }

        return new Plate(parts) { Padding = default }.HorizontalAlignment(HorizontalAlignment.Stretch).Use(FramePlate.Default);
    }

    private static Visual CreateKeys((string Keys, string Text)[] keys)
    {
        var table = new Grid { ColumnSpacing = 24, RowSpacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch }.Columns(Track.Auto, Track.Share(1));
        for (var i = 0; i < keys.Length; i++)
        {
            table.Cell(i, 0, new TextBlock(keys[i].Keys).Kind(TextKind.Code)).Cell(i, 1, new TextBlock(keys[i].Text).Color(ThemeColor.InkSoft));
        }

        return table;
    }
}
