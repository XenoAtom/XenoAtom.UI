// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A text whose parts have different looks, and its links.</summary>
[TestClass]
public sealed class ParagraphTests
{
    private static readonly Uri s_notes = new("https://example.com/notes");
    private static readonly Uri s_mail = new("mailto:somebody@example.com");

    [TestMethod]
    public void Paragraph_KeepsTheContract()
    {
        ControlContract.Verify(static () => Create(), new ContractOptions { Change = static visual => ((Paragraph)visual).Color = ((Paragraph)visual).Color.IsInherited ? ThemeColor.InkSoft : default });
        ControlContract.Verify(static () => Create().IsSelectable(true));
        ControlContract.Verify(static () => new Paragraph("No links").IsSelectable(true));
    }

    [TestMethod]
    public void Paragraph_LooksLikeTimbre() => StateSheet.Capture(static () => Create().Width(230), new StateSheetOptions
    {
        Scale = 2,
        Densities = [Density.Regular],
        Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato],
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Hovered", static (app, _) => app.Find(Role.Link, "release notes of this version").Hover()),
            new("With the keyboard", static (app, _) => app.PressKey(Key.Tab)),
            new("Selected", static (app, _) =>
            {
                app.Find<Paragraph>().Visual.IsSelectable = true;
                app.PressKey(Key.Tab);
                app.PressKey(Key.A, KeyModifiers.Control);
            }),
            ControlState.Disabled,
            new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
        ],
    }).Verify();

    /// <summary>The paragraph wraps as one text: it is as high as a text block with the same words.</summary>
    [TestMethod]
    public void Runs_WrapAsOneText()
    {
        var (paragraph, text) = (new Paragraph("one tw", "o three", " four"), new TextBlock("one two three four"));
        using var app = Show(new VStack(paragraph, text) { Width = 60 });
        Assert.AreEqual(text.Size, paragraph.Size);
        Assert.AreEqual(text.Shown!.Lines.Length, paragraph.Shown!.Lines.Length);
        CollectionAssert.AreEqual((string[])["one two three four", "one two three four"], app.FindAll(Role.Text).Select(static node => node.Name).ToArray());
        app.Run(() => paragraph.Runs = null);
        Assert.AreEqual(18, paragraph.Size.Height);
        app.Run(() => paragraph.Runs = [new ParagraphRun("")]);
        Assert.AreEqual(18, paragraph.Size.Height);
    }

    [TestMethod]
    public void Links_AreStops_AndOpen()
    {
        var after = new Button("After");
        using var app = Show(new VStack(Create(), after));
        app.PressKey(Key.Tab);
        var notes = app.Find(Role.Link, "release notes of this version");
        Assert.IsTrue(notes.IsFocused);
        app.PressKey(Key.Enter);
        Assert.AreEqual(s_notes, app.System.Launcher.Links.Single());
        app.PressKey(Key.Tab);
        Assert.IsTrue(app.Find(Role.Link, "us").IsFocused);
        app.PressKey(Key.Space);
        Assert.AreEqual(s_mail, app.System.Launcher.Links[^1]);
        app.PressKey(Key.Tab);
        Assert.IsTrue(after.IsFocused);
        notes.Click();
        app.Find(Role.Link, "us").Click();
        Assert.HasCount(4, app.System.Launcher.Links);
    }

    /// <summary>A link that goes on in the next line is found in both, and not between them.</summary>
    [TestMethod]
    public void ALinkInTwoLines_IsFoundInBoth()
    {
        var paragraph = new Paragraph("Words before it ", new ParagraphRun("and a long link") { Link = s_notes }, " and after") { Width = 150 };
        using var app = Show(paragraph);
        var link = app.Find<ParagraphLink>().Visual;
        using var places = link.GetPlaces(out var count);
        Assert.AreEqual(2, count);
        var origin = link.GetPositionInWindow();
        foreach (var place in places.Span[..count].ToArray())
        {
            var center = new PointF64(origin.X + place.Center.X, origin.Y + place.Center.Y);
            app.MovePointer(center);
            Assert.AreEqual(CursorShape.Hand, app.Cursor);
            Assert.IsTrue(link.IsHovered);
            TextFieldKeyTests.Press(app, center);
            TextFieldKeyTests.Release(app, center);
        }

        Assert.HasCount(2, app.System.Launcher.Links);

        // The first line begins with other words, and the second one ends with some.
        var corner = paragraph.GetPositionInWindow();
        app.MovePointer(new PointF64(corner.X + 5, corner.Y + 9));
        Assert.AreEqual(CursorShape.Default, app.Cursor);
        app.MovePointer(new PointF64(corner.X + places.Span[1].Right + link.Position.X + 5, corner.Y + 27));
        Assert.AreEqual(CursorShape.Default, app.Cursor);
    }

    [TestMethod]
    public void TheApp_TakesALink()
    {
        var log = new List<string>();
        var paragraph = Create().OnLinkOpening(e =>
        {
            log.Add($"{e.Address} {e.Text}");
            e.IsHandled = e.Address == s_notes;
        });
        using var app = Show(paragraph);
        app.Find(Role.Link, "release notes of this version").Click();
        Assert.IsEmpty(app.System.Launcher.Links);
        app.Find(Role.Link, "us").Click();
        Assert.AreEqual(s_mail, app.System.Launcher.Links.Single());
        CollectionAssert.AreEqual((string[])["https://example.com/notes release notes of this version", "mailto:somebody@example.com us"], log);
    }

    [TestMethod]
    [DataRow("file:///etc/passwd")]
    [DataRow("javascript:alert(1)")]
    [DataRow("#a-heading")]
    public void AnotherScheme_IsNeverOpened_AndShown(string address)
    {
        using var app = Show(new Paragraph("See ", new ParagraphRun("this") { Link = new Uri(address, UriKind.RelativeOrAbsolute) }));
        app.Find(Role.Link).Click();
        Assert.IsEmpty(app.System.Launcher.Links);
        Assert.IsNotNull(app.Find(Role.Text, address));
    }

    /// <summary>A link in a text from right to left is where its letters are.</summary>
    [TestMethod]
    public void ALinkFromTheRight_IsAtItsWords()
    {
        var paragraph = new Paragraph("שלום ", new ParagraphRun("עולם") { Link = s_notes }) { Width = 280 };
        using var app = Show(paragraph);
        var link = app.Find<ParagraphLink>().Visual;
        Assert.AreEqual(0, link.Position.X, 1);
        app.Window.FlowDirection = FlowDirection.RightToLeft;
        app.Turn();
        Assert.IsTrue(link.Position.X > 150);
        app.Find(Role.Link).Click();
        Assert.HasCount(1, app.System.Launcher.Links);
    }

    /// <summary>A text that grows keeps its links, so the keyboard stays.</summary>
    [TestMethod]
    public void WhenTheTextGrows_LinksStay()
    {
        var first = new ParagraphRun("first") { Link = s_notes };
        var paragraph = new Paragraph("The ", first);
        using var app = Show(paragraph);
        app.PressKey(Key.Tab);
        var link = app.Find<ParagraphLink>().Visual;
        app.Run(() => paragraph.Runs = ["The ", first, " and the ", new ParagraphRun("second") { Link = s_mail }]);
        Assert.IsTrue(link.IsFocused);
        Assert.HasCount(2, app.FindAll(Role.Link));
        app.PressKey(Key.Tab);
        Assert.IsTrue(app.Find(Role.Link, "second").IsFocused);
        app.Run(() => paragraph.Runs = ["No link"]);
        Assert.IsEmpty(app.FindAll(Role.Link));
        app.Run(() => paragraph.Runs = [new ParagraphRun("part") { Link = new Uri("https://example.com/#a") }]);
        app.Run(() => paragraph.Runs = [new ParagraphRun("part") { Link = new Uri("https://example.com/#b") }]);
        app.Find(Role.Link).Click();
        Assert.AreEqual("https://example.com/#b", app.System.Launcher.Links.Single().AbsoluteUri);
    }

    [TestMethod]
    public void RunsWithOneAddress_AreOneLink()
    {
        using var app = Show(new Paragraph(new ParagraphRun("one ") { Link = s_notes }, new ParagraphRun("link") { Link = s_notes, IsStrong = true }, new ParagraphRun(" another") { Link = new Uri(s_notes.AbsoluteUri) }));
        CollectionAssert.AreEqual((string[])["one link", " another"], app.FindAll(Role.Link).Select(static link => link.Name).ToArray());
    }

    [TestMethod]
    public void ANullRun_IsAnError() => Assert.ThrowsExactly<ArgumentException>(static () => new Paragraph("one", null!));

    [TestMethod]
    [DoNotParallelize]
    public void HoverAndLayout_AllocateNothing()
    {
        var paragraph = Create();
        paragraph.Width = 230;
        using var app = Show(paragraph);
        var (first, second) = (app.Find(Role.Link, "release notes of this version").Bounds.Center, app.Find(Role.Link, "us").Bounds.Center);
        var isWide = false;
        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.MovePointer(first);
            app.MovePointer(second);
            app.LeavePointer();
            app.PressKey(Key.Tab);
            paragraph.Width = (isWide = !isWide) ? 260 : 230;
            app.Turn();
        }));
    }

    internal static Paragraph Create() => new(
        "Read the ",
        new ParagraphRun("release notes of this version") { Link = s_notes },
        " before you ",
        new ParagraphRun("install") { IsStrong = true },
        " it with ",
        new ParagraphRun("dotnet add") { IsCode = true },
        ". It is ",
        new ParagraphRun("really") { IsEmphasized = true },
        " new, ",
        new ParagraphRun("not old") { IsStruck = true },
        ", with ",
        new ParagraphRun("a fault") { Color = ThemeColor.Fault },
        ". Ask ",
        new ParagraphRun("us") { Link = s_mail },
        ".");

    private static TestApplication Show(Visual content)
    {
        var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = new VStack(content) });
        app.Activate();
        return app;
    }
}
