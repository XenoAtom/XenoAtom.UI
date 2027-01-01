// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>A long page whose parts have visuals only while somebody can see them.</summary>
[TestClass]
public sealed class DocumentFlowTests
{
    private static readonly Uri s_notes = new("https://xenoatom.github.io/notes");

    /// <summary>At each width, also the first time: a part is as high as its text, and the next one begins below it.</summary>
    [TestMethod]
    public void Parts_NeverOverlap()
    {
        for (var width = 120; width < 900; width += 13)
        {
            Check(width, 1);
            Check(width, 1.25);
        }

        static void Check(double width, double scale)
        {
            var flow = new DocumentFlow { Width = width, Height = 440, Parts = { new TextPart("How a string sounds in a computer") { Kind = TextKind.Headline } } };
            for (var i = 0; i < 30; i++)
            {
                flow.Parts.Add(new TextPart("Take some noise, let it go around in a circle, and make it a little softer each time.") { Indent = i % 3, Marker = i % 2 == 0 ? "•" : null });
            }

            using var app = new TestApplication(() => new Window("Test") { Content = new VStack(flow) }, scale);
            foreach (var part in flow.Parts)
            {
                if (part.Row is { ContentPart: Paragraph text } row)
                {
                    var needed = text.Shown!.Height;
                    Assert.IsLessThanOrEqualTo(row.Size.Height + 1, text.Position.Y + needed, $"{width}, {scale}, {part}");
                }
            }
        }
    }

    [TestMethod]
    public void Flow_KeepsTheContract() => ControlContract.Verify(static () =>
    {
        // All of it can be seen, also with large texts: the height of a part that nobody has seen is an estimate.
        var page = CreatePage();
        page.Parts.RemoveRange(3, 5);
        page.Parts.Add(new CodePart("dotnet run"));
        return page;
    });

    [TestMethod]
    public void Flow_LooksLikeTimbre() => StateSheet.Capture(static () => new DocumentFlow(CreatePage().Parts) { Width = 340, Height = 420 }, new StateSheetOptions
    {
        Scale = 1,
        Densities = [Density.Regular],
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Selected", static (app, _) =>
            {
                app.PressKey(Key.Tab);
                app.PressKey(Key.A, KeyModifiers.Control);
            }),
            new("Without the keyboard", static (app, _) => app.Run(app.Find<DocumentFlow>().Visual.SelectAllText)),
            ControlState.Disabled,
        ],
    }).Verify();

    [TestMethod]
    public void LongPage_HasVisualsForWhatIsSeen()
    {
        var flow = CreateLongPage(10_000);
        using var app = Show(flow);
        Assert.IsTrue(flow.Rows.Rows.Length is > 5 and < 60, $"{flow.Rows.Rows.Length} rows.");
        Assert.AreSame(flow.Parts[0], flow.TopPart);
        app.PressKey(Key.Tab);
        app.PressKey(Key.End);
        Assert.AreSame(flow.Parts[^1], flow.Rows.Rows[^1] is FlowRow last ? last.Part : null);
        Assert.AreEqual(flow.ScrollPart.PeekMaxOffset().Y, flow.ScrollPart.Offset.Y);
        app.PressKey(Key.Home);
        Assert.AreEqual(0, flow.ScrollPart.Offset.Y);
        app.PressKey(Key.PageDown);
        Assert.IsTrue(flow.ScrollPart.Offset.Y > 100);
    }

    [TestMethod]
    public void GoTo_ShowsThePartAtTheTop()
    {
        var flow = CreateLongPage(1_000);
        using var app = Show(flow);
        foreach (var index in new[] { 700, 20, 999, 0, 500 })
        {
            app.Run(() => Assert.IsTrue(flow.GoTo(flow.Parts[index])));
            var isShort = flow.Rows.GetPlace(index).Top > flow.ScrollPart.PeekMaxOffset().Y;
            Assert.AreEqual(isShort ? flow.ScrollPart.PeekMaxOffset().Y : index == 0 ? 0 : flow.Rows.GetPlace(index).Top, flow.ScrollPart.Offset.Y, .6, $"Part {index}.");
            if (!isShort)
            {
                Assert.AreSame(flow.Parts[index], flow.TopPart);
            }
        }

        app.Run(() => Assert.IsFalse(flow.GoTo(new TextPart("of another page"))));
    }

    [TestMethod]
    public void Selection_GoesOverPartsWithoutVisuals()
    {
        var flow = CreateLongPage(2_000);
        using var app = Show(flow);
        app.PressKey(Key.Tab);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.PressKey(Key.C, KeyModifiers.Control);
        var all = string.Join('\n', flow.Parts.Select(static part => Text(part)));
        Assert.AreEqual(all, app.System.Clipboard.Text);

        // Each row that comes into view shows that it is selected.
        app.PressKey(Key.PageDown);
        app.PressKey(Key.PageDown);
        var row = (FlowRow)flow.Rows.Rows[3];
        Assert.AreEqual(Text(row.Part!).Length, row.TextPart!.Selection!.Range.Length);

        // The end that moves is at the end of the page, and the key brings it into view.
        app.PressKey(Key.Left, KeyModifiers.Shift);
        Assert.AreEqual(all[..^1], flow.GetSelectedText());
        Assert.IsTrue(flow.ScrollPart.Offset.Y > flow.ScrollPart.PeekMaxOffset().Y - 100);
        app.PressKey(Key.Escape);
        Assert.AreEqual("", flow.GetSelectedText());
    }

    [TestMethod]
    public void Pointer_SelectsOverParts()
    {
        var flow = CreatePage();
        using var app = Show(flow);
        var (first, second) = (Find(flow, 0), Find(flow, 1));
        Press(app, At(first, 2, 9));
        Move(app, At(second, 900, 4));
        Assert.StartsWith("Release notes\nVersion 2 opens", flow.GetSelectedText());
        TextFieldKeyTests.Release(app, At(second, 900, 4));
        Assert.IsTrue(flow.IsFocused);

        // A picture is selected whole, with what the app says about it.
        app.Run(flow.SelectAllText);
        var text = flow.GetSelectedText();
        Assert.Contains("\n• Search in all files\n", text);
        Assert.Contains("\ndotnet add package XenoAtom.UI\nThe new window\n", text);
        Assert.IsFalse(Row(flow, 6).SelectionColor.IsInherited);
        Press(app, At(first, 2, 9));
        TextFieldKeyTests.Release(app, At(first, 2, 9));
        Assert.IsTrue(Row(flow, 6).SelectionColor.IsInherited);
    }

    [TestMethod]
    public void Keys_GoThroughAPicture()
    {
        var flow = new DocumentFlow { Parts = { new TextPart("ab"), new VisualPart(() => new Plate { Width = 40, Height = 30 }) { Text = "Picture" }, new TextPart("cd") } };
        using var app = Show(flow);
        app.PressKey(Key.Tab);
        app.PressKey(Key.End, KeyModifiers.Shift);
        app.PressKey(Key.Right, KeyModifiers.Shift);
        Assert.AreEqual("ab", flow.GetSelectedText());
        app.PressKey(Key.Right, KeyModifiers.Shift);
        Assert.AreEqual("ab\nPicture", flow.GetSelectedText());
        app.PressKey(Key.Right, KeyModifiers.Shift);
        app.PressKey(Key.Right, KeyModifiers.Shift);
        Assert.AreEqual("ab\nPicture\nc", flow.GetSelectedText());
        app.PressKey(Key.Up, KeyModifiers.Shift);
        Assert.AreEqual("ab\nPicture", flow.GetSelectedText());
        app.PressKey(Key.Up, KeyModifiers.Shift);
        Assert.AreEqual("a", flow.GetSelectedText());
        app.PressKey(Key.Down, KeyModifiers.Shift);
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Assert.StartsWith("ab\nPicture", flow.GetSelectedText());
    }

    [TestMethod]
    public void Change_KeepsWhatIsRead()
    {
        var flow = CreateLongPage(500);
        using var app = Show(flow);
        app.Run(() => flow.GoTo(flow.Parts[250]));
        var (part, before) = (flow.Parts[251], At(Find(flow, 251), 0, 0));

        // Above it a part comes, one goes, and one gets longer that nobody sees.
        app.Run(() =>
        {
            flow.Parts.Insert(10, new TextPart("A new one"));
            flow.Parts.RemoveAt(100);
            ((TextPart)flow.Parts[200]).Runs = [string.Concat(Enumerable.Repeat("much longer now ", 80))];
        });
        Assert.AreEqual(before.Y, At(Find(flow, flow.Parts.IndexOf(part)), 0, 0).Y, .6);

        // What is seen shows its change.
        app.Run(() => ((TextPart)part).Runs = ["Another text"]);
        Assert.AreEqual("Another text", part.Row!.TextPart!.Shown!.Text.ToString());
    }

    [TestMethod]
    public void FollowsEnd_UntilSomebodyScrolls()
    {
        var flow = CreateLongPage(60);
        flow.FollowsEnd = true;
        using var app = Show(flow);
        AssertIsAtEnd();
        var answer = new TextPart("An answer");
        app.Run(() => flow.Parts.Add(answer));
        AssertIsAtEnd();
        for (var i = 0; i < 5; i++)
        {
            app.Run(() => answer.Runs = [.. answer.Runs!, " that gets longer and longer, with more words than one line has room for"]);
            AssertIsAtEnd();
        }

        app.PressKey(Key.Tab);
        app.PressKey(Key.PageUp);
        var offset = flow.ScrollPart.Offset.Y;
        app.Run(() => flow.Parts.Add(new TextPart("Below")));
        Assert.AreEqual(offset, flow.ScrollPart.Offset.Y);
        app.PressKey(Key.End);
        app.Run(() => flow.Parts.Add(new TextPart("Below again")));
        AssertIsAtEnd();

        void AssertIsAtEnd() => Assert.AreEqual(flow.ScrollPart.PeekMaxOffset().Y, flow.ScrollPart.Offset.Y, .6);
    }

    [TestMethod]
    public void FollowsEnd_GoesOn_WhenNothingIsSelectedAnyMore()
    {
        var flow = CreateLongPage(60);
        flow.FollowsEnd = true;
        using var app = Show(flow);
        app.Run(flow.SelectAllText);
        app.Run(flow.ClearSelection);
        app.Run(() => flow.Parts.Add(new TextPart("Below")));
        Assert.AreEqual(flow.ScrollPart.PeekMaxOffset().Y, flow.ScrollPart.Offset.Y, .6);

        // What came meanwhile is read first.
        app.Run(flow.SelectAllText);
        var offset = flow.ScrollPart.Offset.Y;
        app.Run(() => flow.Parts.Add(new TextPart("Below again")));
        app.Run(flow.ClearSelection);
        app.Run(() => flow.Parts.Add(new TextPart("And again")));
        Assert.AreEqual(offset, flow.ScrollPart.Offset.Y, .6);
    }

    [TestMethod]
    public void FollowsEnd_Rests_WhileSomethingIsSelected()
    {
        var flow = CreateLongPage(60);
        using var app = Show(flow);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Right, KeyModifiers.Shift);
        Assert.AreNotEqual("", flow.GetSelectedText());
        app.Run(() => flow.FollowsEnd = true);
        app.Turn();
        Assert.AreEqual(0, flow.ScrollPart.Offset.Y);

        // Who goes there wants to read on.
        app.Run(flow.ClearSelection);
        app.PressKey(Key.End);
        app.Run(() => flow.Parts.Add(new TextPart("Below")));
        Assert.AreEqual(flow.ScrollPart.PeekMaxOffset().Y, flow.ScrollPart.Offset.Y, .6);
    }

    /// <summary>The app goes to a part, and the end is seen, or not.</summary>
    [TestMethod]
    [DataRow("last", true)]
    [DataRow("middle and last", true)]
    [DataRow("near the end", true)]
    [DataRow("middle", false)]
    [DataRow("last and selected", false)]
    public void FollowsEnd_GoesOn_WhenGoToReachesTheEnd(string way, bool follows)
    {
        var flow = CreateLongPage(60);
        flow.FollowsEnd = true;
        using var app = Show(flow);
        if (way.StartsWith("middle", StringComparison.Ordinal))
        {
            app.Run(() => flow.GoTo(flow.Parts[30]));
            app.Turn();
        }

        if (way.EndsWith("selected", StringComparison.Ordinal))
        {
            app.Run(flow.SelectAllText);
        }

        if (way != "middle")
        {
            app.Run(() => flow.GoTo(flow.Parts[way == "near the end" ? ^2 : ^1]));
        }

        app.Turn();
        var offset = flow.ScrollPart.Offset.Y;
        app.Run(() => flow.Parts.Add(new TextPart("Below")));
        app.Turn();
        Assert.AreEqual(follows ? flow.ScrollPart.PeekMaxOffset().Y : offset, flow.ScrollPart.Offset.Y, .6);
        Assert.AreEqual(follows, offset != flow.ScrollPart.Offset.Y);
    }

    /// <summary>A last part that is higher than the view is read from its start.</summary>
    [TestMethod]
    public void GoTo_ALongLastPart_ShowsItsStart()
    {
        var flow = CreateLongPage(60);
        var last = new TextPart(string.Join(' ', Enumerable.Repeat("many words", 2_000)));
        flow.Parts.Add(last);
        flow.FollowsEnd = true;
        using var app = Show(flow);
        app.Run(() => flow.GoTo(last));
        app.Turn();
        Assert.AreSame(last, flow.TopPart);
        Assert.IsLessThan(flow.ScrollPart.PeekMaxOffset().Y - 100, flow.ScrollPart.Offset.Y);
    }

    [TestMethod]
    public void FollowsEnd_GoesThere_WhenItIsTurnedOn()
    {
        var flow = CreateLongPage(60);
        using var app = Show(flow);
        app.Run(() => flow.ScrollPart.ScrollTo(new PointF64(0, 50), Motion.None));
        app.Run(() => flow.FollowsEnd = true);
        app.Turn();
        Assert.IsGreaterThan(50, flow.ScrollPart.Offset.Y);
        Assert.AreEqual(flow.ScrollPart.PeekMaxOffset().Y, flow.ScrollPart.Offset.Y, .6);
    }

    [TestMethod]
    public void HotReload_StaysWhereSomebodyReads()
    {
        using var app = new HotReloadTests.Reloaded(static () => new Window("Test") { Width = 500, Height = 400, Content = CreateLongPage(60).FollowsEnd(true) });
        app.Turn();
        Find().ScrollPart.ScrollTo(new PointF64(0, 50), Motion.None);
        app.Turn();
        Assert.IsTrue(app.Reload());
        app.Turn();
        Find().Parts.Add(new TextPart("Below"));
        app.Turn();
        Assert.AreEqual(50, Find().ScrollPart.Offset.Y, .6);

        DocumentFlow Find() => (DocumentFlow)app.Window.Content!;
    }

    [TestMethod]
    public void Keys_SelectFromTheFirstTextInTheView()
    {
        var flow = CreateLongPage(100);
        using var app = Show(flow);
        app.PressKey(Key.Tab);
        app.Run(() => flow.GoTo(flow.Parts[50]));
        app.PressKey(Key.Right, KeyModifiers.Shift);
        Assert.AreEqual(Text(flow.Parts[50])[..1], flow.GetSelectedText());
    }

    /// <summary>The height of what nobody has seen is an estimate, so its row has to come first.</summary>
    [TestMethod]
    public void Keys_ShowAPictureThatNobodyHasSeen()
    {
        var flow = CreateLongPage(400);
        flow.Parts.Add(new VisualPart(() => new Plate { Width = 40, Height = 300 }) { Text = "Picture" });
        using var app = Show(flow);
        app.PressKey(Key.Tab);
        app.PressKey(Key.End, KeyModifiers.Shift | KeyModifiers.Control);
        app.Turn();
        var (row, view) = (Row(flow, 400), flow.ScrollPart);
        Assert.AreEqual(view.PeekMaxOffset().Y, view.Offset.Y, 100);
        Assert.IsTrue(row.ContentPart!.CanBeSeen());
    }

    [TestMethod]
    public void ARow_GoesWithTheSelection()
    {
        var (flow, count) = (CreateLongPage(100), 0);
        flow.Parts.Add(new VisualPart(() =>
        {
            count++;
            return new Plate { Width = 40, Height = 30 };
        }));
        using var app = Show(flow);
        app.Run(flow.SelectAllText);
        app.Turn();
        Assert.AreEqual(1, count);
        Assert.IsNotNull(flow.Rows.Find(100));
        app.Run(flow.ClearSelection);
        app.Turn();
        Assert.IsNull(flow.Rows.Find(100));
        Assert.IsNull(flow.Parts[100].Row);
    }

    [TestMethod]
    [DoNotParallelize]
    public void APartThatWasTakenOut_DoesNotKeepTheFlow()
    {
        var part = new TextPart("Kept by the app");
        var flow = Use(part);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.IsFalse(flow.TryGetTarget(out _));
        GC.KeepAlive(part);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference<DocumentFlow> Use(TextPart part)
        {
            var flow = CreateLongPage(5);
            using var app = Show(flow);
            app.Run(() => flow.Parts.Insert(0, part));
            app.Run(flow.SelectAllText);
            app.Run(() => flow.Parts.Remove(part));
            app.Turn();
            return new WeakReference<DocumentFlow>(flow);
        }
    }

    [TestMethod]
    public void AColorizerOfTheApp_CanBeWrong()
    {
        var flow = new DocumentFlow { Parts = { new CodePart("abc\ndef") { Colorizer = new WrongColorizer() } } };
        using var app = Show(flow);
        Assert.AreEqual("abc\ndef", Row(flow, 0).TextPart!.Shown!.Text.ToString());
    }

    [TestMethod]
    public void PartAbove_IsOneThatIsShown()
    {
        var flow = CreateLongPage(4);
        flow.ItemFilter = part => !ReferenceEquals(part, flow.Parts[1]);
        using var app = Show(flow);
        Assert.AreSame(flow.Parts[0], Row(flow, 1).PartAbove);
        Assert.AreSame(flow.Parts[2], Row(flow, 2).PartAbove);
        Assert.IsNull(Row(flow, 0).PartAbove);
    }

    [TestMethod]
    public void OneVisual_ComesBackAsItWas()
    {
        var flow = CreateLongPage(300);
        var field = new TextBox { Name = "Note" };
        var made = 0;
        flow.Parts.Insert(1, new VisualPart(field));
        flow.Parts.Insert(2, new VisualPart(() => new Plate { Width = 20, Height = made++ + 20 }));
        using var app = Show(flow);
        app.Run(() => field.Text = "written");
        app.Run(() => flow.GoTo(flow.Parts[200]));
        Assert.IsNull(field.Window);
        app.Run(() => flow.GoTo(flow.Parts[0]));
        Assert.IsNotNull(field.Window);
        Assert.AreEqual("written", field.Text);
        Assert.AreEqual(2, made);

        // While somebody writes in it, it stays.
        app.Run(() => app.Window.SetFocus(field));
        app.Run(() => flow.GoTo(flow.Parts[200]));
        Assert.IsTrue(field.IsFocused);
        app.Run(() => flow.Parts.Remove(flow.Parts[1]));
        Assert.IsNull(field.Window);
    }

    [TestMethod]
    public void Code_HasColorsAndIsCopied()
    {
        var part = new CodePart("a # one\nb\n#two") { Title = "Script", Colorizer = new HashColorizer() };
        var flow = new DocumentFlow { Parts = { part } };
        using var app = Show(flow);
        Assert.AreEqual("a # one\nb\n#two", string.Concat(part.GetRuns(Theme.Nocturne).Select(static run => run.Text)));
        CollectionAssert.AreEqual(new[] { "a ", "# one", "\nb\n", "#two" }, part.GetRuns(Theme.Nocturne).Select(static run => run.Text).ToArray());
        Assert.AreEqual(ThemeColor.InkFaint, part.GetRuns(Theme.Nocturne)[1].Color);
        app.Find(Role.Button, "Copy").Press();
        Assert.AreEqual("a # one\nb\n#two", app.System.Clipboard.Text);
    }

    /// <summary>A colorizer with a palette of its own does not know the ground, and is asked only once.</summary>
    [TestMethod]
    public void Code_WithItsOwnPalette_CanBeReadInEachTheme()
    {
        var colorizer = new PaletteColorizer();
        var flow = new DocumentFlow { Parts = { new CodePart("dark\nlight") { Colorizer = colorizer } } };
        using var app = Show(flow);
        foreach (var theme in new[] { Theme.Aubade, Theme.Nocturne })
        {
            app.Run(() => app.Window.Use(theme));
            app.Turn();
            var inks = Row(flow, 0).TextPart!.Runs!.Where(static run => run.Text != "\n").Select(run => theme[run.Color]).ToArray();
            Assert.HasCount(2, inks);
            Assert.IsTrue(inks.All(ink => ThemeColors.GetContrast(ink, theme[ThemeColor.Well]) >= 4.5), $"{theme.Name}: {string.Join(' ', inks)} on {theme[ThemeColor.Well]}");
        }

        app.Run(() => app.Window.Use(Theme.Marcato));
        app.Turn();
        Assert.IsTrue(Row(flow, 0).TextPart!.Runs!.Where(static run => run.Text != "\n").All(static run => run.Color == ThemeColor.OkInk));
        Assert.AreEqual(2, colorizer.Calls);
    }

    [TestMethod]
    public void Filter_HidesAChapter()
    {
        var flow = CreateLongPage(40);
        using var app = Show(flow);
        app.PressKey(Key.Tab);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Run(() => flow.ItemFilter = part => flow.Parts.IndexOf(part) is < 3 or > 37);
        Assert.AreEqual(5, flow.ItemCount);
        Assert.IsFalse(flow.GoTo(flow.Parts[10]));
        Assert.HasCount(5, flow.GetSelectedText().Split('\n'));
    }

    [TestMethod]
    public void Link_IsPressedOrSelected()
    {
        var opened = 0;
        var flow = CreatePage();
        flow.AddHandler(Paragraph.LinkOpeningEvent, (_, e) => e.IsHandled = ++opened > 0);
        using var app = Show(flow);
        var link = flow.Parts[1].Row!.TextPart!.Children[0];
        app.Find(Role.Link, "release notes").Click();
        Assert.AreEqual(1, opened);
        Press(app, At(link, 4, 9));
        Move(app, At(link, 40, 9));
        TextFieldKeyTests.Release(app, At(link, 40, 9));
        Assert.AreEqual(1, opened);
        Assert.IsTrue(flow.GetSelectedText().Length > 2);
    }

    [TestMethod]
    public void Reader_FindsHeadingsAndTexts()
    {
        using var app = Show(CreatePage());
        app.Find(Role.Heading, "Release notes");
        app.Find(Role.Code, "dotnet add package XenoAtom.UI");
        Assert.AreEqual(Role.Document, app.Find<DocumentFlow>().Role);
    }

    /// <summary>Code begins at the left side in each language, and all else at the side of the language.</summary>
    [TestMethod]
    public void FromRightToLeft_CodeStaysAsItIs()
    {
        var flow = new DocumentFlow { Width = 400, Height = 200, FlowDirection = FlowDirection.RightToLeft, Parts = { new TextPart("Text"), new CodePart("a\n    b") { Title = "Code" } } };
        using var app = Show(flow);
        Assert.IsTrue(((Paragraph)Find(flow, 0)).IsRightToLeft);
        Assert.IsFalse(Find(flow, 1).IsRightToLeft);
        Assert.IsLessThan(Row(flow, 1).TitlePart!.GetPositionInWindow().X, Find(flow, 1).GetPositionInWindow().X);
    }

    /// <summary>The room above a part says what belongs together, also after somebody has put a part between them.</summary>
    [TestMethod]
    public void TheRoomAbove_FollowsThePartAbove()
    {
        var flow = new DocumentFlow { Width = 400, Height = 300, Parts = { new TextPart("Text"), new TextPart("One") { Marker = "1." }, new TextPart("Two") { Marker = "2." } } };
        using var app = Show(flow);
        Assert.IsGreaterThan(GetRoom(2), GetRoom(1));
        flow.Parts.Insert(2, new TextPart("Between"));
        app.Turn();
        Assert.AreEqual(GetRoom(1), GetRoom(3));

        double GetRoom(int index) => Find(flow, index).Position.Y;
    }

    /// <summary>The steady state: a page that rests or scrolls over rows that it has made needs no memory.</summary>
    [TestMethod]
    [DoNotParallelize]
    public void Scrolling_AllocatesNothing()
    {
        var flow = new DocumentFlow { Width = 400, Height = 300 };
        for (var i = 0; i < 400; i++)
        {
            flow.Parts.Add(i % 8 == 0 ? new TextPart("A chapter") { Kind = TextKind.Heading } : new TextPart("Some words that are long enough for two lines at this width, and a ", new ParagraphRun("code") { IsCode = true }) { Marker = i % 2 == 0 ? "•" : null });
        }

        using var app = Show(flow);
        var step = 0;
        void Scroll() => flow.ScrollPart.ScrollTo(new PointF64(0, ++step % 2 == 0 ? 900 : 940), Motion.None);
        for (var i = 0; i < 6; i++)
        {
            app.Allocations(Scroll);
        }

        Assert.AreEqual(0, (long)app.Allocations(Scroll));
        Assert.AreEqual(0, (long)app.Allocations(static () => { }));
    }

    private static string Text(FlowPart part) => ((ISelectableText)part).Text.ToString();

    private static DocumentFlow CreatePage() => new()
    {
        Name = "Release notes",
        Parts =
        {
            new TextPart("Release notes") { Kind = TextKind.Title },
            new TextPart("Version 2 opens ", new ParagraphRun("large files") { IsStrong = true }, " at once. The ", new ParagraphRun("release notes") { Link = s_notes }, " have all of it."),
            new TextPart("Search in all files") { Marker = "•" },
            new TextPart("With regular expressions, and with a preview of what a replacement does") { Marker = "•", Indent = 1 },
            new TextPart("It is the first editor that does not wait for my disk.") { IsQuote = true },
            new CodePart("dotnet add package XenoAtom.UI") { Title = "Shell" },
            new VisualPart(static () => new Plate(new TextBlock("A picture")) { Width = 120, Height = 40 }) { Text = "The new window" },
            new CodePart("dotnet run"),
        },
    };

    private static DocumentFlow CreateLongPage(int count)
    {
        var parts = new BindableList<FlowPart>();
        for (var i = 0; i < count; i++)
        {
            parts.Add(i % 20 == 0
                ? new TextPart($"Chapter {i / 20}") { Kind = TextKind.Heading }
                : new TextPart(string.Concat(Enumerable.Repeat($"Sentence {i} has some words. ", (i * 7 % 5) + 1)).TrimEnd()));
        }

        return new DocumentFlow(parts) { Name = "Page" };
    }

    private static FlowRow Row(DocumentFlow flow, int index) => (FlowRow)flow.Rows.Find(index)!;

    private static Visual Find(DocumentFlow flow, int index) => Row(flow, index).ContentPart!;

    private static PointF64 At(Visual visual, double x, double y) => visual.GetPositionInWindow() is var origin ? new PointF64(origin.X + x, origin.Y + y) : default;

    private static void Press(TestApplication app, PointF64 place)
    {
        // A click soon after another one would belong to it.
        app.Advance(TimeSpan.FromSeconds(2));
        TextFieldKeyTests.Press(app, place);
    }

    private static void Move(TestApplication app, PointF64 place)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = place, HeldButtons = PointerButtons.Left });

    private static TestApplication Show(DocumentFlow flow)
    {
        var app = new TestApplication(() => new Window("Test") { Width = 500, Height = 400, Content = flow });
        app.Activate();
        return app;
    }

    private sealed class WrongColorizer : ITextColorizer
    {
        public TextColorState ColorLine(ReadOnlySpan<char> line, TextColorState state, TextColorSpans colors)
        {
            colors.Add(0, line.Length + 10, TextColorKind.Keyword);
            return state;
        }
    }

    private sealed class PaletteColorizer : ITextColorizer
    {
        public int Calls { get; private set; }

        public TextColorState ColorLine(ReadOnlySpan<char> line, TextColorState state, TextColorSpans colors)
        {
            Calls++;
            colors.Add(new TextColorSpan(0, line.Length, TextColorKind.String) { Color = ThemeColor.Parse(line is "dark" ? "#101018" : "#F4F4F0") });
            return state;
        }
    }

    private sealed class HashColorizer : ITextColorizer
    {
        public TextColorState ColorLine(ReadOnlySpan<char> line, TextColorState state, TextColorSpans colors)
        {
            if (line.IndexOf('#') is >= 0 and var start)
            {
                colors.Add(start, line.Length - start, TextColorKind.Comment);
            }

            return state;
        }
    }
}
