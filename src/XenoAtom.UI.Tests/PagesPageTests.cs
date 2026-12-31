// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The samples of <c>doc/pages.md</c>.</summary>
[TestClass]
public sealed class PagesPageTests
{
    [TestMethod]
    public void Page_HasThisCode() => PageCode.Verify("pages.md");

    [TestMethod]
    public void ReleaseNotes_AreThere()
    {
        var source = new Bitmap(new Size32(4, 2), BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, new byte[32]);
        var page =
            new DocumentFlow
            {
                Name = "Release notes",
                Parts =
                {
                    new TextPart("Release notes") { Kind = TextKind.Title },
                    new TextPart("Version 2 opens ", new TextRun("large files") { IsStrong = true }, "."),
                    new TextPart("Search in all files") { Marker = "•" },
                    new CodePart("dotnet add package XenoAtom.UI") { Title = "Shell" },
                    new VisualPart(() => new Image(source)) { Text = "The new window" },
                },
            };
        using var app = TestApplication.Show(page);
        page.SelectAllText();
        Assert.AreEqual("Release notes\nVersion 2 opens large files.\n• Search in all files\ndotnet add package XenoAtom.UI\nThe new window", page.GetSelectedText());
    }

    [TestMethod]
    public void ALink_GoesToAChapter()
    {
        var page = new DocumentFlow { Height = 200, Parts = { new TextPart("See ", new TextRun("the end") { Link = new Uri("#end", UriKind.Relative) }) } };
        for (var i = 0; i < 100; i++)
        {
            page.Parts.Add(new TextPart($"Part {i}"));
        }

        page.Parts.Insert(60, new TextPart("The end") { Kind = TextKind.Heading });
        page.AddHandler(Paragraph.LinkOpenedEvent, (_, e) =>
        {
            if (FindChapter(e.Address) is { } chapter)
            {
                page.GoTo(chapter);
                e.IsHandled = true;
            }
        });
        using var app = TestApplication.Show(new VStack(page));
        app.Find(Role.Link, "the end").Click();
        app.Turn();
        Assert.AreSame(page.Parts[60], page.TopPart);

        FlowPart? FindChapter(Uri address) => address.OriginalString == "#end" ? page.Parts[60] : null;
    }
}
