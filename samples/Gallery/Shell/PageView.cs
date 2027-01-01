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
    /// <summary>The distance between two sections, and between two columns of them.</summary>
    public const double Distance = 32;

    /// <summary>Gets the width of a text of about 75 letters. Longer lines are hard to read.</summary>
    public static double ReadingWidth => 560 * Math.Max(1, Application.Current.Theme.TextScale);

    public static Visual Create(GalleryPage page, Shelf shelf)
    {
        // At the start is what the person can try, and at the end the code. In a wide window they stand beside each other.
        var main = Stack();
        if (page is { StartsWithSample: true, Sample: { } first })
        {
            main.Add(WithCode(new Plate(first.Create()) { Padding = default, HorizontalAlignment = HorizontalAlignment.Stretch }.Use(FramePlate.Default), first.File));
        }

        if (page.Body is { } body)
        {
            main.Add(body(shelf).HorizontalAlignment(HorizontalAlignment.Stretch));
        }

        if (page.Stage is { } createStage)
        {
            var stage = CreateStage(createStage());
            main.Add(page.StartsWithSample ? Section("Try its properties", null, stage) : stage);
        }

        var sections = Sections([.. page.Examples.Select(static example => Section(example.Title, example.Text, example.Create()))]);
        if (page.Keys.Length > 0)
        {
            sections.Add(Section("Keys", null, Table([.. page.Keys.Select(static key => (key.Keys, (Visual)new TextBlock(key.Text).Color(ThemeColor.InkSoft)))])));
        }

        if (sections.Children.Length > 0)
        {
            main.Add(sections);
        }

        var summary = new TextBlock(page.Summary).Kind(TextKind.BodyLarge).Color(ThemeColor.InkSoft).MaxWidth(static () => ReadingWidth);
        var content = Stack(page.Banner is { } banner
            ? new VStack(banner(shelf).HorizontalAlignment(HorizontalAlignment.Stretch), new VStack(summary, CreateLinks(page)).Spacing(10)).Spacing(20).HorizontalAlignment(HorizontalAlignment.Stretch)
            : new VStack(new TextBlock(page.Name).Kind(TextKind.Headline), summary, CreateLinks(page)).Spacing(6));
        if (page.StartsWithSample || page.Sample is not { } sample)
        {
            content.Add(main);
        }
        else
        {
            var code = Section("In code", null, new VStack(
                new Plate(sample.Create()).Padding(20).HorizontalAlignment(HorizontalAlignment.Stretch).Use(FramePlate.Default),
                CodeView.Create(sample.File)).Spacing(8).HorizontalAlignment(HorizontalAlignment.Stretch));
            if (page.IsWide)
            {
                content.Add(main);
                content.Add(code);
            }
            else
            {
                content.Add(new Beside(main, code) { ColumnWidth = 420, SecondWidth = 800, Spacing = Distance });
            }
        }

        return new PagePlace(content);
    }

    /// <summary>Creates the links to the website: the page of the control, and the one of the guide.</summary>
    private static WrapStack CreateLinks(GalleryPage page)
    {
        var links = new WrapStack { Spacing = 20, LineSpacing = 4 };
        if (page.IsControl)
        {
            links.Add(CreateLink(Icons.Globe, $"{page.Name} on the website", Website.GetControl(page.Name)));
        }

        if (page.Guide is { } guide)
        {
            links.Add(CreateLink(Icons.Book, $"Guide: {guide.Title}", guide));
        }

        return links;
    }

    private static HStack CreateLink(IconData icon, string text, WebPage page)
        => new HStack(new Icon(icon).Color(ThemeColor.InkFaint), new Link(text, page.Address)) { Spacing = 6 };

    /// <summary>Puts sections below each other, and in a wide window beside each other.</summary>
    public static Columns Sections(params ReadOnlySpan<Visual> sections) => Fill(new Columns { ColumnWidth = 400, Spacing = Distance, LineSpacing = Distance }, sections);

    private static Columns Stack(params ReadOnlySpan<Visual> sections) => Fill(new Columns { LineSpacing = Distance }, sections);

    private static Columns Fill(Columns columns, ReadOnlySpan<Visual> sections)
    {
        foreach (var section in sections)
        {
            columns.Add(section);
        }

        return columns;
    }

    /// <summary>Puts a button below a sample that shows its code.</summary>
    public static Visual WithCode(Visual sample, string file)
        => new VStack(sample, new Collapsible("Code", () => CodeView.Create(file)) { IndentsContent = false, HorizontalAlignment = HorizontalAlignment.Stretch }) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };

    /// <summary>Creates a heading with something below it.</summary>
    public static Visual Section(string title, string? text, Visual content)
    {
        var heading = new VStack(new TextBlock(title).Kind(TextKind.Heading)).Spacing(2);
        if (text is not null)
        {
            heading.Add(new TextBlock(text).Color(ThemeColor.InkSoft).MaxWidth(static () => ReadingWidth));
        }

        return new VStack(heading, content).Spacing(12).HorizontalAlignment(HorizontalAlignment.Stretch);
    }

    /// <summary>Creates a table of names and what belongs to them. Where it is narrow, such as with large texts, each name stands above.</summary>
    public static Form Table(params ReadOnlySpan<(string Name, Visual Content)> rows)
    {
        var table = new Form();
        foreach (var (name, content) in rows)
        {
            var row = new Field(name, content).Use(NameField.Default);
            ((TextBlock)row.LabelPart).Kind = TextKind.Code;
            table.Add(row);
        }

        return table;
    }

    private static Visual CreateStage(Stage stage)
    {
        var alignment = stage.FillsWidth ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
        var content = stage.Below is { } below ? new VStack(stage.Control, below.HorizontalAlignment(HorizontalAlignment.Stretch)) { Spacing = 8 } : stage.Control;
        var control = new ZStack(content.HorizontalAlignment(alignment).VerticalAlignment(VerticalAlignment.Center)) { Padding = stage.FillsWidth ? new InsetsF64(20) : new InsetsF64(24, 36), MinHeight = 120, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        return new Plate(stage.Knobs.Length == 0 ? control : new Beside(
            control,
            Table([.. stage.Knobs.Select(static knob => (knob.Name, knob.Editor))]).Spacing(6).Padding(new InsetsF64(16, 12))) { ColumnWidth = 340, SecondWidth = 420, Spacing = 1, HasLine = true })
        {
            Padding = default,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        }.Use(FramePlate.Default);
    }
}
