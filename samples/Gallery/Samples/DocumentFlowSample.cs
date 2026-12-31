// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Code;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A page with its chapters above it. The one that somebody reads is marked, and a press goes to it.</summary>
internal static class DocumentFlowSample
{
    public static Visual Create()
    {
        var volume = new State<double>(40);
        var page = new DocumentFlow
        {
            Name = "How to write a page",
            Height = 420,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Parts =
            {
                Chapter("Texts"),
                new TextPart("A page is a list of parts. A text has ", new ParagraphRun("strong") { IsStrong = true }, " words, ", new ParagraphRun("code") { IsCode = true }, " and ",
                    new ParagraphRun("links") { Link = new Uri("https://github.com/XenoAtom") }, " in it, and wraps at the width of the page."),
                new TextPart("Select from here down to the end, and copy. All of it is in the clipboard, also what you have never seen.") { IsQuote = true },
                Chapter("Lists"),
                new TextPart("The marker is a text of your own.") { Marker = "1." },
                new TextPart("So a list begins at any number.") { Marker = "2." },
                new TextPart("A list in a list stands further in.") { Marker = "•", Indent = 1 },
                Chapter("Code"),
                new CodePart("page.Parts.Add(new TextPart(\"One more\"));\npage.GoTo(page.Parts[^1]);") { Title = "C#", Colorizer = CSharpColorizer.Default },
                new TextPart("A long line of code scrolls, and the button at the corner copies all lines."),
                Chapter("Controls"),
                new TextPart("Everything else is a visual: a picture, a chart, or a control that works at its place."),
                new VisualPart(() => new HStack(
                    new Slider(volume) { Name = "Volume", Maximum = 100, Width = 180 },
                    new TextBlock(() => $"{volume.Value:N0} %") { Kind = TextKind.Numeric }) { Spacing = 12 }),
                new TextPart("Its function makes it when somebody scrolls there, and it goes when they leave. The volume stays, because it is a state of the app."),
            },
        };

        var chapters = new WrapStack { Spacing = 4 };
        foreach (var part in page.Parts)
        {
            if (part is TextPart { Kind: TextKind.Heading, Runs: [var title, ..] })
            {
                chapters.Add(new Button(title.Text) { Kind = ButtonKind.Quiet }.IsChecked(() => FindChapter(page) == part).Click(() => page.GoTo(part)));
            }
        }

        return new VStack(chapters, page) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static TextPart Chapter(string title) => new(title) { Kind = TextKind.Heading };

    /// <summary>Finds the heading at the top of the view, or the last one above it.</summary>
    private static FlowPart? FindChapter(DocumentFlow page)
        => page.TopPart is { } top ? page.Parts.Take(page.Parts.IndexOf(top) + 1).LastOrDefault(static part => part is TextPart { Kind: TextKind.Heading }) : null;
}
