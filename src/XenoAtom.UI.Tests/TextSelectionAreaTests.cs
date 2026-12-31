// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Selects over several texts.</summary>
[TestClass]
public sealed class TextSelectionAreaTests
{
    [TestMethod]
    public void Area_KeepsTheContract() => ControlContract.Verify(static () => new TextSelectionArea(new VStack(new Paragraph("One text"), new Paragraph("and another one"))));

    [TestMethod]
    public void Area_LooksLikeTimbre() => StateSheet.Capture(static () => new TextSelectionArea(CreateArticle()) { Width = 200 }, new StateSheetOptions
    {
        Scale = 1,
        Densities = [Density.Regular],
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("With the keyboard", static (app, _) => app.PressKey(Key.Tab)),
            new("Selected", static (app, _) =>
            {
                app.PressKey(Key.Tab);
                app.PressKey(Key.Down, KeyModifiers.Shift);
                app.PressKey(Key.Down, KeyModifiers.Shift);
            }),
            new("Without the keyboard", static (app, _) => app.Run(app.Find<TextSelectionArea>().Visual.SelectAllText)),
            ControlState.Disabled,
        ],
    }).Verify();

    [TestMethod]
    public void Pointer_SelectsOverTexts_AndTheKeysCopy()
    {
        var article = CreateArticle();
        var area = new TextSelectionArea(article);
        using var app = Show(area);
        var (first, last) = ((Paragraph)article.Children[0], (Paragraph)article.Children[1]);
        Click(app, At(first, 2, 9), 1, isUp: false);
        Assert.IsTrue(area.IsFocused);
        Move(app, At(last, 500, 9));
        Assert.AreEqual("The title\nSome words", area.GetSelectedText());

        // Back above the start: the other way, and nothing of the text below stays.
        Move(app, At(first, 500, 9));
        Assert.AreEqual("The title", area.GetSelectedText());
        Move(app, At(last, 500, 9));
        TextFieldKeyTests.Release(app, At(last, 500, 9));
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("The title\nSome words", app.System.Clipboard.Text);

        Click(app, At(last, 2, 9), 2, isUp: false);
        Move(app, At(first, 60, 9));
        Assert.AreEqual("title\nSome", area.GetSelectedText());
        TextFieldKeyTests.Release(app, At(first, 60, 9));

        // The keyboard goes, and the selection too.
        app.Run(() => app.Window.SetFocus(null));
        Assert.AreEqual("", area.GetSelectedText());
    }

    /// <summary>Texts in one row of a table have a tab between them, and all others a new line. A text without letters has no line.</summary>
    [TestMethod]
    public void Copy_HasTabsInARow_AndLinesElsewhere()
    {
        var area = new TextSelectionArea(CreateArticle());
        using var app = Show(area);
        app.PressKey(Key.Tab);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("The title\nSome words\nName\tSize\na\t1\nb\nThe end", app.System.Clipboard.Text);
    }

    [TestMethod]
    public void Keys_GoFromTextToText()
    {
        var area = new TextSelectionArea(CreateArticle());
        using var app = Show(area);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Right, KeyModifiers.Shift);
        Assert.AreEqual("T", area.GetSelectedText());
        app.PressKey(Key.End, KeyModifiers.Shift);
        Assert.AreEqual("The title", area.GetSelectedText());
        app.PressKey(Key.Right, KeyModifiers.Shift);
        app.PressKey(Key.Right, KeyModifiers.Shift);
        Assert.AreEqual("The title\nS", area.GetSelectedText());
        app.PressKey(Key.Left, KeyModifiers.Shift);
        app.PressKey(Key.Left, KeyModifiers.Shift);
        Assert.AreEqual("The title", area.GetSelectedText());
        app.PressKey(Key.Right, KeyModifiers.Shift | KeyModifiers.Control);
        app.PressKey(Key.Right, KeyModifiers.Shift | KeyModifiers.Control);
        Assert.StartsWith("The title\nSome", area.GetSelectedText());
        app.PressKey(Key.End, KeyModifiers.Shift | KeyModifiers.Control);
        Assert.EndsWith("The end", area.GetSelectedText());
        app.PressKey(Key.Home, KeyModifiers.Shift | KeyModifiers.Control);
        Assert.AreEqual("", area.GetSelectedText());
        app.PressKey(Key.Down, KeyModifiers.Shift);
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Assert.AreEqual("The title\nSome words", area.GetSelectedText().TrimEnd());
        app.PressKey(Key.Up, KeyModifiers.Shift);
        Assert.AreEqual("The title", area.GetSelectedText().TrimEnd());
    }

    /// <summary>What uses the pointer or has a selection of its own keeps both, and its words are not in the copy.</summary>
    [TestMethod]
    public void WhatUsesThePointer_IsNotSelected()
    {
        var (first, own, inner, clicked) = (new TextBlock("first"), new TextBlock("own") { IsSelectable = true }, new TextSelectionArea(new Paragraph("inner")), 0);
        var card = new Plate(new TextBlock("card"));
        card.PointerClicked += (Visual _, ref PointerEvent _) => clicked++;
        var area = new TextSelectionArea(new VStack(first, own, inner, new Button("No text"), new TextBox { Text = "field" }, new Slider(), card, new Plate(new TextBlock("last"))));
        using var app = Show(area);
        app.Run(area.SelectAllText);
        Assert.AreEqual("first\nlast", area.GetSelectedText());

        var place = own.GetPositionInWindow();
        Click(app, new PointF64(place.X + 5, place.Y + 9), 2);
        Assert.IsTrue(own.IsFocused);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("own", app.System.Clipboard.Text);

        // There is one selection: the next one ends the one before.
        Click(app, At(first, 5, 9), 2);
        Assert.AreEqual("first", area.GetSelectedText());
        Assert.AreEqual(0, own.Selection!.Range.Length);
        Click(app, At(card, 5, 5), 1);
        Assert.AreEqual(1, clicked);
        Assert.AreEqual("first", area.GetSelectedText());
    }

    /// <summary>A click on a link opens it. A drag that begins on it selects, in an area and in a text alone.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Links_OpenWithAClick_AndSelectWithADrag(bool isInArea)
    {
        var text = new Paragraph("Read ", new ParagraphRun("this page") { Link = new Uri("https://example.com/") }, " today") { IsSelectable = !isInArea };
        var area = isInArea ? new TextSelectionArea(text) : null;
        using var app = Show((Visual?)area ?? text);
        app.Find(Role.Link).Click();
        Assert.HasCount(1, app.System.Launcher.Links);
        Click(app, At(text, 5, 9), 2);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("Read", app.System.Clipboard.Text);

        Click(app, At(text, text.Shown!.GetCaret(7).Left, 9), 1, isUp: false);
        Move(app, At(text, text.Shown!.GetCaret(16).Left, 9));
        Assert.AreEqual(CursorShape.Text, app.Cursor);
        TextFieldKeyTests.Release(app, At(text, text.Shown!.GetCaret(16).Left, 9));
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("is page t", app.System.Clipboard.Text);
        Assert.HasCount(1, app.System.Launcher.Links);
    }

    [TestMethod]
    public void SelectsText_LeavesAPartOut()
    {
        var numbers = new VStack(new TextBlock("1"), new TextBlock("2")).SelectsText(false);
        var area = new TextSelectionArea(new HStack(numbers, new VStack(new TextBlock("one"), new TextBlock("two"))));
        using var app = Show(area);
        app.Run(area.SelectAllText);
        Assert.AreEqual("one\ntwo", area.GetSelectedText());
        app.Run(() => numbers.SelectsText(true));
        Assert.AreEqual("one\ntwo", area.GetSelectedText());
        app.Run(area.SelectAllText);
        Assert.AreEqual("1\n2\none\ntwo", area.GetSelectedText());
        app.Run(() => numbers.Children[1].SelectsText(false));
        Assert.AreEqual("1\none\ntwo", area.GetSelectedText());
        Assert.AreEqual(0, ((TextBlock)numbers.Children[1]).Selection!.Range.Length);
    }

    /// <summary>The pointer shows that it can select over a text, and not in a gap or over what keeps the pointer.</summary>
    [TestMethod]
    public void Cursor_SaysWhereATextIs()
    {
        var (text, button, own) = (new TextBlock("A text"), new Button("Button"), new TextBox());
        var area = new TextSelectionArea(new VStack(text, button, own) { Spacing = 20 });
        using var app = Show(area);
        app.MovePointer(At(text, 5, 9));
        Assert.AreEqual(CursorShape.Text, app.Cursor);
        app.MovePointer(At(text, 5, text.Size.Height + 8));
        Assert.AreEqual(CursorShape.Default, app.Cursor);
        app.MovePointer(At(button, 9, 9));
        Assert.AreEqual(CursorShape.Default, app.Cursor);
        app.MovePointer(At(own, 9, 9));
        Assert.AreEqual(CursorShape.Text, app.Cursor);
    }

    /// <summary>Beside a gap in one column is a text of the other one. The pointer and the keys stay in their column.</summary>
    [TestMethod]
    public void Columns_StayApart()
    {
        var left = new VStack([.. Enumerable.Range(0, 9).Select(static i => new TextBlock($"side {i}"))]);
        var right = new VStack(new TextBlock("one"), new TextBlock("two"), new TextBlock("three")) { Spacing = 30 };
        var area = new TextSelectionArea(new HStack(left, right) { Spacing = 20 });
        using var app = Show(area);
        var (one, two) = ((TextBlock)right.Children[0], (TextBlock)right.Children[1]);
        Click(app, At(one, 0, 9), 1, isUp: false);
        for (var y = 9.0; y < two.GetPositionInWindow().Y - one.GetPositionInWindow().Y; y += 3)
        {
            Move(app, At(one, 12, y));
            Assert.StartsWith("o", area.GetSelectedText(), $"{y}");
            Assert.DoesNotContain("side", area.GetSelectedText(), $"{y}");
        }

        TextFieldKeyTests.Release(app, At(one, 0, 40));
        Click(app, At(one, 0, 9), 1);
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Assert.AreEqual("one", area.GetSelectedText());
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Assert.AreEqual("one\ntwo", area.GetSelectedText());
        app.PressKey(Key.Up, KeyModifiers.Shift);
        Assert.AreEqual("one", area.GetSelectedText());
    }

    /// <summary>What is scrolled away in an inner view lies below the text that follows, and the pointer does not mean it.</summary>
    [TestMethod]
    public void TextsBeyondAnInnerView_AreNotUnderThePointer()
    {
        var inner = new VStack([.. Enumerable.Range(0, 30).Select(static i => new TextBlock($"Text {i}"))]);
        var after = new TextBlock("after");
        var area = new TextSelectionArea(new VStack(new ScrollViewer(inner) { Height = 60 }, after));
        using var app = Show(area);
        Click(app, At(after, 1, 9), 2);
        Assert.AreEqual("after", area.GetSelectedText());
        Click(app, At((TextBlock)inner.Children[0], 1, 9), 1, isUp: false);
        Move(app, At(after, 500, 9));
        Assert.AreEqual(string.Join('\n', Enumerable.Range(0, 30).Select(static i => $"Text {i}")) + "\nafter", area.GetSelectedText());
    }

    /// <summary>In a dock layout the status below the page comes after it, although it was added before.</summary>
    [TestMethod]
    public void Tabs_AndAEdgeLayout_AreReadInTheirOrder()
    {
        var tabs = new TabView(new Tab("First", new TextBlock("page")), new Tab("Second", new TextBlock("hidden")));
        var area = new TextSelectionArea(new EdgeLayout().Top(new TextBlock("title")).Bottom(new TextBlock("status")).Right(new TextBlock("aside")).Center(tabs));
        using var app = Show(area, 160);
        app.Run(area.SelectAllText);
        Assert.AreEqual("title\npage\naside\nstatus", area.GetSelectedText());
    }

    [TestMethod]
    public void ShiftClick_AndEscape()
    {
        var article = CreateArticle();
        var area = new TextSelectionArea(article);
        using var app = Show(area);
        Click(app, At((Paragraph)article.Children[0], 1, 9), 1);
        TextFieldKeyTests.Press(app, At(article.Children[1], article.Children[1].Size.Width - 1, 9), KeyModifiers.Shift);
        TextFieldKeyTests.Release(app, At(article.Children[1], article.Children[1].Size.Width - 1, 9));
        Assert.AreEqual("The title\nSome words", area.GetSelectedText());
        app.PressKey(Key.Escape);
        Assert.AreEqual("", area.GetSelectedText());
        Assert.IsTrue(area.IsFocused);

        // The third click takes a paragraph, and a drag goes on with paragraphs.
        Click(app, At((Paragraph)article.Children[0], 20, 9), 3, isUp: false);
        Move(app, At((Paragraph)article.Children[1], 3, 9));
        Assert.AreEqual("The title\nSome words", area.GetSelectedText());
        TextFieldKeyTests.Release(app, At((Paragraph)article.Children[1], 3, 9));
    }

    /// <summary>The pointer below the view moves the text under it, and the selection grows. It ends with the text, and then no timer runs.</summary>
    [TestMethod]
    public void ThePointerBelowTheView_ScrollsAndSelects()
    {
        var texts = new VStack([.. Enumerable.Range(0, 40).Select(static i => new Paragraph($"Text {i}"))]);
        var area = new TextSelectionArea(texts);
        var viewer = new ScrollViewer(area) { Height = 100 };
        using var app = Show(viewer);
        Click(app, At((Paragraph)texts.Children[0], 2, 9), 1, isUp: false);
        Move(app, new PointF64(30, 190));
        app.Advance(TimeSpan.FromMilliseconds(200));
        Assert.IsTrue(viewer.Offset.Y > 0);
        app.Advance(TimeSpan.FromSeconds(5));
        Assert.AreEqual(viewer.MaxOffset.Y, viewer.Offset.Y);
        Assert.AreEqual(string.Join('\n', Enumerable.Range(0, 40).Select(static i => $"Text {i}")), area.GetSelectedText());
        AssertRests(app);
        Move(app, new PointF64(30, -60));
        app.Advance(TimeSpan.FromSeconds(5));
        Assert.AreEqual(0, viewer.Offset.Y);
        TextFieldKeyTests.Release(app, new PointF64(30, -60));
        AssertRests(app);

        static void AssertRests(TestApplication app)
        {
            app.FinishMotion();
            var frames = app.FrameCount;
            app.Advance(TimeSpan.FromSeconds(2));
            Assert.AreEqual(frames, app.FrameCount);
        }
    }

    [TestMethod]
    public void KeysScroll_ToThePlace()
    {
        var texts = new VStack([.. Enumerable.Range(0, 40).Select(static i => new Paragraph($"Text {i}"))]);
        var area = new TextSelectionArea(texts);
        var viewer = new ScrollViewer(area) { Height = 100 };
        using var app = Show(viewer);
        app.Run(() => area.Focus());
        for (var i = 0; i < 12; i++)
        {
            app.PressKey(Key.Down, KeyModifiers.Shift);
        }

        app.FinishMotion();
        Assert.IsTrue(viewer.Offset.Y > 0);
        app.PressKey(Key.PageDown, KeyModifiers.Shift);
        app.PressKey(Key.End, KeyModifiers.Shift | KeyModifiers.Control);
        app.FinishMotion();
        Assert.AreEqual(viewer.MaxOffset.Y, viewer.Offset.Y, 1);
    }

    /// <summary>An end is a place in a text. What is between both ends counts while it is there.</summary>
    [TestMethod]
    public void Selection_StaysWithItsTexts()
    {
        var (first, second, third) = (new TextBlock("one"), new Paragraph("two"), new TextBlock("three"));
        var texts = new VStack(first, second, third, new TextBlock("four"));
        var area = new TextSelectionArea(texts);
        using var app = Show(area);
        Click(app, At(first, first.Shown!.GetCaret(1).Left, 9), 1, isUp: false);
        Move(app, At(third, third.Shown!.GetCaret(4).Left, 9));
        TextFieldKeyTests.Release(app, At(third, third.Shown!.GetCaret(4).Left, 9));
        Expect("ne\ntwo\nthre");

        // Between them, all of a text is selected, also what was not there before.
        app.Run(() => second.Runs = ["another one"]);
        Expect("ne\nanother one\nthre");
        app.Run(() => texts.Insert(1, new TextBlock("new")));
        Expect("ne\nnew\nanother one\nthre");
        app.Run(() => second.IsVisible = false);
        Expect("ne\nnew\nthre");
        app.Run(() => second.IsVisible = true);

        // A text with an end is shorter, longer, and somewhere else.
        app.Run(() => third.Text = "th");
        Expect("ne\nnew\nanother one\nth");
        app.Run(() => third.Text = "thirteen");
        Expect("ne\nnew\nanother one\nthir");
        app.Run(() =>
        {
            texts.Remove(third);
            texts.Insert(0, third);
        });
        Expect("teen\no");
        app.Run(() => texts.Remove(first));
        Expect("");
        app.PressKey(Key.Down, KeyModifiers.Shift);
        app.Run(area.SelectAllText);
        app.Run(() => area.Content = null);
        Expect("");
        app.PressKey(Key.Down, KeyModifiers.Shift);
        app.PressKey(Key.A, KeyModifiers.Control);
        Expect("");

        void Expect(string text)
        {
            Assert.AreEqual(text, area.GetSelectedText());

            // What is drawn is what is copied.
            Assert.AreEqual(text, string.Join('\n', texts.Children.ToArray().OfType<ISelectableText>()
                .Where(static item => item is { Shown: not null, Selection.Range.Length: > 0, Host.IsVisible: true })
                .Select(static item => item.Shown!.Text[item.Selection!.Range.Start..item.Selection.Range.End].ToString())));
        }
    }

    /// <summary>A text that is cut is copied whole.</summary>
    [TestMethod]
    public void ACutText_IsCopiedWhole()
    {
        var cut = new TextBlock("A long text that does not fit into its place") { Wrapping = TextWrapping.NoWrap, Width = 80 };
        var area = new TextSelectionArea(new VStack(new TextBlock("before"), cut, new TextBlock("after")));
        using var app = Show(area);
        Assert.IsTrue(cut.IsTrimmed);
        app.Run(area.SelectAllText);
        Assert.AreEqual("before\nA long text that does not fit into its place\nafter", area.GetSelectedText());
    }

    [TestMethod]
    public void Menu_CopiesAndSelectsAll()
    {
        var area = new TextSelectionArea(CreateArticle());
        using var app = Show(area);
        app.Find<Paragraph>(static item => item.Kind == TextKind.Title).RightClick();
        app.Find(Role.MenuItem, "Select all").Click();
        app.Find<Paragraph>(static item => item.Kind == TextKind.Title).RightClick();
        app.Find(Role.MenuItem, "Copy").Click();
        Assert.EndsWith("The end", app.System.Clipboard.Text!);
    }

    [TestMethod]
    [DoNotParallelize]
    public void SelectionThatGrows_AllocatesNothing()
    {
        var article = CreateArticle();
        var area = new TextSelectionArea(article);
        using var app = Show(area);
        Click(app, At((Paragraph)article.Children[0], 2, 9), 1, isUp: false);
        var x = 0;
        Assert.AreEqual(0, app.Allocations(() =>
        {
            x = (x + 7) % 60;
            Move(app, At((Paragraph)article.Children[1], x, 9));
            Move(app, At((Paragraph)article.Children[3], x, 9));
        }));
    }

    private static VStack CreateArticle()
    {
        var table = new Grid { ColumnSpacing = 24 }.Columns(Track.Auto, Track.Auto);
        string[][] rows = [["Name", "Size"], ["a", "1"], ["b", ""]];
        for (var row = 0; row < rows.Length; row++)
        {
            for (var column = 0; column < 2; column++)
            {
                table.Cell(row, column, new Paragraph(rows[row][column]));
            }
        }

        return new VStack(new Paragraph("The title") { Kind = TextKind.Title }, new Paragraph("Some ", new ParagraphRun("words") { IsStrong = true }), table, new Paragraph("The end")) { Spacing = 8 };
    }

    private static PointF64 At(Visual text, double x, double y) => text.GetPositionInWindow() is var place ? new PointF64(place.X + x, place.Y + y) : default;

    private static void Click(TestApplication app, PointF64 place, int count, bool isUp = true)
    {
        // A click soon after another one would belong to it.
        app.Advance(TimeSpan.FromSeconds(2));
        for (var i = 1; i <= count; i++)
        {
            TextFieldKeyTests.Press(app, place);
            if (isUp || i < count)
            {
                TextFieldKeyTests.Release(app, place);
            }
        }
    }

    private static void Move(TestApplication app, PointF64 place)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = place, HeldButtons = PointerButtons.Left });

    private static TestApplication Show(Visual content, double height = double.NaN)
    {
        if (!double.IsNaN(height))
        {
            content.Height = height;
        }

        var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 400, Content = new VStack(content) });
        app.Activate();
        return app;
    }
}
