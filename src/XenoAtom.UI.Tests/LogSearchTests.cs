// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A search in a log goes from match to match. And what a screen reader and other languages get.</summary>
[TestClass]
public sealed class LogSearchTests
{
    private static readonly TimeSpan s_frame = TimeSpan.FromMilliseconds(17);

    [TestMethod]
    public void FindNext_GoesThroughAllMatches_AndBeginsAnew()
    {
        var view = Create("one two", "Two two", "three", "two");
        using var app = Show(view);
        var found = new List<(long, int)>();
        app.Run(() =>
        {
            view.SearchText = "two";
            view.ScrollTo(0, Motion.None);
        });
        for (var i = 0; i < 5; i++)
        {
            app.Run(() => Assert.IsTrue(view.FindNext()));
            found.Add(Get(view));
        }

        CollectionAssert.AreEqual(new List<(long, int)> { (0, 4), (1, 0), (1, 4), (3, 0), (0, 4) }, found);
        found.Clear();
        for (var i = 0; i < 4; i++)
        {
            app.Run(() => Assert.IsTrue(view.FindPrevious()));
            found.Add(Get(view));
        }

        CollectionAssert.AreEqual(new List<(long, int)> { (3, 0), (1, 4), (1, 0), (0, 4) }, found);
        app.Run(() =>
        {
            view.MatchesCase = true;
            Assert.IsTrue(view.FindNext());
        });
        Assert.AreEqual((1, 4), Get(view));
        app.Run(() =>
        {
            view.SearchText = "nowhere";
            Assert.IsFalse(view.FindNext());
            Assert.IsFalse(view.FindPrevious());
        });
        Assert.AreEqual((1, 4), Get(view), "What was selected stays.");
        app.Run(() =>
        {
            view.SearchText = null;
            Assert.IsFalse(view.FindNext());
        });
    }

    [TestMethod]
    public void AMatch_IsSeenInTheNextFrame_AndTheLogStaysThere()
    {
        var document = new LogDocument();
        LogViewTests.AddLines(document, 5000);
        document.Add("a needle");
        LogViewTests.AddLines(document, 5000);
        var view = new LogView(document) { SearchText = "needle" };
        using var app = Show(view);
        app.Run(() => Assert.IsTrue(view.FindPrevious()));
        app.Turn();
        Assert.IsFalse(view.IsFollowing);
        var row = view.Rows.Find(5000)!;
        var top = row.GetPositionInWindow().Y;
        Assert.IsTrue(top >= 0 && top + row.Size.Height <= view.Size.Height, $"{top}");
        LogViewTests.AddLines(document, 5000);
        app.Advance(s_frame);
        Assert.AreEqual(top, view.Rows.Find(5000)!.GetPositionInWindow().Y);
    }

    [TestMethod]
    [DataRow(KeyboardStyle.Windows, Key.F3, KeyModifiers.None)]
    [DataRow(KeyboardStyle.Mac, Key.F3, KeyModifiers.None)]
    [DataRow(KeyboardStyle.Mac, Key.G, KeyModifiers.System)]
    public void Keys_GoToTheNextMatch(KeyboardStyle style, Key key, KeyModifiers modifiers)
    {
        var view = Create("two", "one", "two");
        using var app = Show(view, new TestOptions { KeyboardStyle = style });
        app.Run(() => view.Focus());
        app.PressKey(key, modifiers);
        Assert.IsTrue(view.IsFollowing, "Nobody searches.");
        app.Run(() => view.SearchText = "two");
        app.PressKey(key, modifiers);
        Assert.AreEqual((0, 0), Get(view));
        app.PressKey(key, modifiers);
        Assert.AreEqual((2, 0), Get(view));
        app.PressKey(key, modifiers | KeyModifiers.Shift);
        Assert.AreEqual((0, 0), Get(view));
    }

    [TestMethod]
    public void AFilter_HidesMatchesToo()
    {
        var view = Create("two a", "two b", "two c").Filter(static line => !line.Text.EndsWith("b"));
        view.SearchText = "two";
        using var app = Show(view);
        app.Run(() => view.ScrollTo(0, Motion.None));
        app.Run(() => view.FindNext());
        app.Run(() => view.FindNext());
        Assert.AreEqual((2, 0), Get(view));
    }

    [TestMethod]
    public void AMatchBehindTheEllipsis_ChangesThePicture()
    {
        // Somebody who goes to such a match has to see where it is.
        var view = Create("start " + new string('x', 500) + " needle");
        using var app = Show(view);
        var before = app.Capture();
        app.Run(() => view.SearchText = "needle");
        Assert.IsFalse(before.Pixels.SequenceEqual(app.Capture().Pixels));
        app.Run(() => view.SearchText = "nowhere");
        Assert.IsTrue(before.Pixels.SequenceEqual(app.Capture().Pixels));
        app.Run(() =>
        {
            view.SearchText = "needle";
            view.Wrapping = TextWrapping.Wrap;
            Assert.IsTrue(view.FindNext());
        });
        Assert.AreEqual((0, 507), Get(view));
    }

    [TestMethod]
    public void AScreenReader_GetsTheTextFirst_AndNoSequences()
    {
        var document = new LogDocument();
        document.Add(LogSeverity.Info, LogViewTests.Start, "network", "\e[32mok\e[0m, joined");
        document.Add(LogSeverity.Error, LogViewTests.Start, "", "Stopped");
        using var app = Show(new LogView(document) { Name = "Messages" });
        CollectionAssert.AreEqual(new[] { "ok, joined, network, 21:47:02.114", "Error: Stopped, 21:47:02.114" }, app.FindAll(Role.ListItem).Select(static row => row.Name).ToArray());
        Assert.AreEqual("Messages", app.Find(Role.Log).Name);
    }

    [TestMethod]
    public void Words_AndNumbers_FollowTheLanguage()
    {
        var view = LogFollowTests.Create(10);
        view.IsFollowing = false;
        using var app = Show(view, new TestOptions { Culture = CultureInfo.GetCultureInfo("de-DE") });
        app.Run(() => app.Application.Use(new German()));
        LogViewTests.AddLines(view.Document, 12_345);
        app.Advance(s_frame);
        var bar = app.Find(Role.Button, $"{view.NewLineCount.ToString("N0", CultureInfo.GetCultureInfo("de-DE"))} neue Zeilen");
        StringAssert.Contains(bar.Name, "12.");
        bar.Click();
        Assert.IsTrue(view.IsFollowing);
    }

    private sealed class German : UIStrings
    {
        public override string GetNewLines(long count) => count == 1 ? "{0} neue Zeile" : "{0} neue Zeilen";

        public override string ToTheEnd => "zum Ende";
    }

    private static (long, int) Get(LogView view) => (view.Selected.Start.Number, view.Selected.Start.Column);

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
}
