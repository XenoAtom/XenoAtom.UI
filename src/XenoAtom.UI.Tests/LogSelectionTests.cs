// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Text in a log is selected over many lines with the pointer and the keyboard, and copied.</summary>
[TestClass]
public sealed class LogSelectionTests
{
    private const string Time = "21:47:02.114";
    private static readonly TimeSpan s_frame = TimeSpan.FromMilliseconds(17);

    [TestMethod]
    public void ADrag_SelectsCharacters_InOneLineAndOverSeveral()
    {
        var view = Create("alpha one", "beta two", "gamma three");
        using var app = Show(view);
        Drag(app, At(view, 0, 2), At(view, 0, 7));
        Assert.AreEqual("pha o", Read(app, view));

        // What is selected from its start has its time and its source.
        Drag(app, At(view, 0, 6), At(view, 2, 5));
        Assert.AreEqual($"one\n{Time}\ttest\tbeta two\n{Time}\ttest\tgamma", Read(app, view));

        // The other way it is the same.
        Drag(app, At(view, 2, 5), At(view, 0, 6));
        Assert.AreEqual($"one\n{Time}\ttest\tbeta two\n{Time}\ttest\tgamma", Read(app, view));

        // From the time of a line.
        Drag(app, new PointF64(20, At(view, 1, 0).Y), At(view, 1, 4));
        Assert.AreEqual($"{Time}\ttest\tbeta", Read(app, view));
    }

    [TestMethod]
    public void AClick_SelectsNothing_ADoubleClickAWord_AndTheThirdTheLine()
    {
        var view = Create("alpha one", "beta-two three", "last");
        using var app = Show(view);
        var place = At(view, 1, 11);
        Press(app, place, 1);
        Release(app, place);
        Assert.AreEqual("", Read(app, view));
        Assert.IsTrue(view.IsFollowing, "Who only clicks still sees the newest line.");
        Press(app, place, 2);
        Release(app, place);
        Assert.AreEqual("three", Read(app, view));
        Assert.IsFalse(view.IsFollowing);
        Press(app, place, 3);
        Release(app, place);
        Assert.AreEqual($"{Time}\ttest\tbeta-two three", Read(app, view));

        // Words that a drag passes are selected whole, and the first one stays.
        Press(app, place, 2);
        Move(app, At(view, 0, 7));
        Release(app, At(view, 0, 7));
        Assert.AreEqual($"one\n{Time}\ttest\tbeta-two three", Read(app, view));
        Press(app, place, 1);
        Release(app, place);
        Assert.AreEqual("", Read(app, view), "Another click takes the selection away.");
    }

    [TestMethod]
    public void Shift_WithAClick_GoesOnFromTheSamePlace()
    {
        var view = Create("alpha one", "beta two", "gamma three");
        using var app = Show(view);
        Drag(app, At(view, 1, 2), At(view, 1, 4));
        Press(app, At(view, 2, 5), 1, KeyModifiers.Shift);
        Release(app, At(view, 2, 5));
        Assert.AreEqual($"ta two\n{Time}\ttest\tgamma", Read(app, view));
        Press(app, At(view, 0, 6), 1, KeyModifiers.Shift);
        Release(app, At(view, 0, 6));
        Assert.AreEqual($"one\n{Time}\ttest\tbe", Read(app, view));
    }

    [TestMethod]
    [DataRow(KeyboardStyle.Windows, KeyModifiers.Control)]
    [DataRow(KeyboardStyle.Mac, KeyModifiers.System)]
    public void Keys_SelectAndCopy(KeyboardStyle style, KeyModifiers primary)
    {
        var view = Create("alpha one", "beta two", "gamma three");
        using var app = Show(view, new TestOptions { KeyboardStyle = style });
        app.Run(() => view.Focus());
        app.PressKey(Key.C, primary);
        Assert.IsNull(app.System.Clipboard.Text, "Nothing is selected yet.");
        app.PressKey(Key.Up, KeyModifiers.Shift);
        app.PressKey(Key.C, primary);
        Assert.AreEqual($"{Time}\ttest\tgamma three", app.System.Clipboard.Text);
        app.PressKey(Key.Up, KeyModifiers.Shift);
        Assert.AreEqual($"{Time}\ttest\tbeta two\n{Time}\ttest\tgamma three", Read(app, view));
        app.PressKey(Key.Right, KeyModifiers.Shift);
        app.PressKey(Key.Right, KeyModifiers.Shift);
        Assert.AreEqual($"eta two\n{Time}\ttest\tgamma three", Read(app, view), "First the time and the source, then one character.");
        app.PressKey(Key.Left, KeyModifiers.Shift);
        Assert.AreEqual($"beta two\n{Time}\ttest\tgamma three", Read(app, view));
        app.PressKey(Key.A, primary);
        app.PressKey(Key.C, primary);
        Assert.AreEqual($"{Time}\ttest\talpha one\n{Time}\ttest\tbeta two\n{Time}\ttest\tgamma three", app.System.Clipboard.Text);
        app.Run(view.ClearSelection);
        Assert.AreEqual("", Read(app, view));
        app.PressKey(Key.Home);
        app.PressKey(Key.End, KeyModifiers.Shift);
        Assert.AreEqual(app.System.Clipboard.Text, Read(app, view));
    }

    [TestMethod]
    public void NewLines_DoNotMoveWhatSomebodySelects()
    {
        var view = LogFollowTests.Create(100);
        using var app = Show(view);
        var (from, to) = (At(view, 95, 0), At(view, 96, 4));
        Press(app, from, 1);
        LogViewTests.AddLines(view.Document, 500);
        app.Advance(s_frame);
        Move(app, to);
        Release(app, to);
        LogViewTests.AddLines(view.Document, 500);
        app.Advance(s_frame);
        Assert.AreEqual($"Line 95\n{Time}\ttest\tLine", Read(app, view));
        Assert.AreEqual((false, 1000), (view.IsFollowing, view.NewLineCount));
    }

    [TestMethod]
    public void ThePointerBeyondTheEdge_MovesTheLines_UntilItIsBack()
    {
        var view = LogFollowTests.Create(1000);
        using var app = Show(view);
        LogFollowTests.Scroll(app, -100);
        var last = ((LogRow)view.Rows.Find(view.Rows.FindIndex(view.ScrollPart.Offset.Y + 100))!).Line.Number;
        Press(app, At(view, last, 0), 1);
        var offset = view.ScrollPart.Offset.Y;
        Move(app, new PointF64(300, view.Size.Height + 40));
        app.Advance(TimeSpan.FromMilliseconds(300));
        var middle = view.ScrollPart.Offset.Y;
        Assert.IsTrue(middle > offset + 100, $"{offset} {middle}");
        app.Advance(TimeSpan.FromMilliseconds(300));
        Assert.IsGreaterThan(middle + 100, view.ScrollPart.Offset.Y);
        Move(app, new PointF64(300, 100));
        offset = view.ScrollPart.Offset.Y;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(offset, view.ScrollPart.Offset.Y);
        Move(app, new PointF64(300, -500));
        app.Advance(TimeSpan.FromSeconds(10));
        Assert.AreEqual(0, view.ScrollPart.Offset.Y);
        Release(app, new PointF64(300, -500));
        var work = app.CountWork(() => app.Advance(TimeSpan.FromSeconds(10)));
        Assert.AreEqual(0, work.Frames, "The timer has ended.");
        StringAssert.Contains(Read(app, view), "Line 0\n");
    }

    [TestMethod]
    public void OnlyWhatIsShown_IsCopied()
    {
        var view = Create("alpha", "beta", "gamma");
        view.Document.Add(LogSeverity.Error, LogViewTests.Start, "", "\e[31mde\e[1mlta\e[0m");
        using var app = Show(view);
        app.Run(view.SelectAllText);
        app.Run(() => view.Filter(static line => !line.Text.StartsWith("b")));
        Assert.AreEqual($"{Time}\ttest\talpha\n{Time}\ttest\tgamma\n{Time}\t\tdelta", Read(app, view), "Neither a hidden line nor a sequence of a terminal.");
        app.Run(() => view.ShowsTime = false);
        Assert.AreEqual("test\talpha\ntest\tgamma\n\tdelta", Read(app, view));
        app.Run(() => view.Filter(static _ => false));
        Assert.AreEqual("", Read(app, view));
    }

    [TestMethod]
    public void LinesThatHaveGone_AreNotCopied_AndOnesThatComeAreNotSelected()
    {
        var document = new LogDocument { Limit = 256 * 1024 };
        LogViewTests.AddLines(document, 100, "Old");
        var view = new LogView(document) { ShowsTime = false };
        using var app = Show(view);
        app.Run(view.SelectAllText);
        LogViewTests.AddLines(document, 20, "New");
        app.Advance(s_frame);
        var text = Read(app, view);
        StringAssert.Contains(text, "Old 99");
        Assert.IsFalse(text.Contains("New", StringComparison.Ordinal));
        LogViewTests.AddLines(document, 50_000, "New");
        app.Advance(s_frame);
        Assert.AreEqual("", Read(app, view));
        app.Run(() => view.Focus());
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Assert.AreEqual(1, Read(app, view).Split('\n').Length);
    }

    [TestMethod]
    public void AMenu_CopiesWhatIsSelected()
    {
        var view = Create("alpha one", "beta two");
        using var app = Show(view);
        Drag(app, At(view, 0, 0), At(view, 0, 5));
        var place = At(view, 0, 2);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Right });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Right });
        app.Turn();
        app.Find(Role.MenuItem, "Copy").Click();
        Assert.AreEqual("alpha", app.System.Clipboard.Text);
    }

    [TestMethod]
    [DoNotParallelize]
    public void ASelectionThatGrows_DrawsOnlyItsLastLinesAgain_AndAllocatesNothing()
    {
        var view = LogFollowTests.Create(1000);
        using var app = new TestApplication(() => new Window("Test") { Width = 1920, Height = 1080, Content = view });
        Press(app, At(view, 960, 2), 1);
        Move(app, At(view, 970, 2));
        var (near, far) = (At(view, 971, 3), At(view, 972, 4));
        var work = app.CountWork(() => app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = near }));
        Assert.AreEqual(0, work.Measured, $"{work}");
        Assert.IsLessThanOrEqualTo(4, work.RecordedGroups, $"{work}");
        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = far });
            app.Turn();
            app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = near });
        }));
    }

    private static LogView Create(params string[] lines)
    {
        var document = new LogDocument();
        foreach (var line in lines)
        {
            document.Add(LogSeverity.Info, LogViewTests.Start, "test", line);
        }

        return new LogView(document);
    }

    private static TestApplication Show(LogView view, TestOptions? options = null) => new(() => new Window("Test") { Width = 600, Height = 300, Content = view }, options ?? new TestOptions());

    private static string Read(TestApplication app, LogView view)
    {
        var text = "";
        app.Run(() => text = view.GetSelectedText());
        return text;
    }

    /// <summary>Gets the point in the window before a character of a line.</summary>
    private static PointF64 At(LogView view, long number, int column)
    {
        foreach (var item in view.Rows.Rows)
        {
            var row = (LogRow)item;
            for (var x = 0.0; row.Line.Number == number && x < row.Size.Width; x++)
            {
                if (row.FindPlace(new PointF64(x, row.Size.Height / 2)).Column == column)
                {
                    var origin = row.GetPositionInWindow();
                    return new PointF64(origin.X + x, origin.Y + (row.Size.Height / 2));
                }
            }
        }

        throw new InvalidOperationException($"The place {column} in line {number} is not shown.");
    }

    private static void Drag(TestApplication app, PointF64 from, PointF64 to)
    {
        Press(app, from, 1);
        Move(app, to);
        Release(app, to);
    }

    private static void Press(TestApplication app, PointF64 place, int count, KeyModifiers modifiers = KeyModifiers.None)
    {
        // The clicks before are too old to count.
        app.Advance(TimeSpan.FromSeconds(2));
        for (var i = 1; i <= count; i++)
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left, Modifiers = modifiers });
            if (i < count)
            {
                app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left });
            }
        }

        app.Turn();
    }

    private static void Move(TestApplication app, PointF64 place)
    {
        app.MovePointer(place);
        app.Turn();
    }

    private static void Release(TestApplication app, PointF64 place)
    {
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left });
        app.Turn();
    }
}
