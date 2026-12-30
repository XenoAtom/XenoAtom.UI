// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a frame of a log costs that gets 100,000 lines each second: all rows show other lines each time.</summary>
[TestClass]
public sealed class LogFrameTests
{
    private const int LinesInFrame = 1667;
    private const long Least = 256 * 1024;
    private static readonly TimeSpan s_frame = TimeSpan.FromMilliseconds(17);

    public enum Kind
    {
        Following,
        Paused,
        Filtered,
        Wrapped,
        Searched,
        Selected,
    }

    [TestMethod]
    [DoNotParallelize]
    [DataRow(Kind.Following)]
    [DataRow(Kind.Paused)]
    [DataRow(Kind.Filtered)]
    [DataRow(Kind.Wrapped)]
    [DataRow(Kind.Searched)]
    [DataRow(Kind.Selected)]
    public void AFlood_AllocatesNothing(Kind kind)
    {
        var view = Create(kind);
        using var app = Show(view, TestThreads.Two);
        if (kind == Kind.Selected)
        {
            // The program can go on, although something is selected.
            app.Run(() =>
            {
                view.SelectAllText();
                view.IsFollowing = true;
            });
        }
        else if (kind == Kind.Paused)
        {
            app.Run(() => view.ScrollTo(view.ItemCount / 2, Motion.None));
            app.Advance(s_frame);
        }

        var allocated = app.AllocationsByThread(() => Write(app, view.Document));
        Assert.AreEqual(0, allocated.Total, $"{allocated}");
        Assert.AreEqual(kind == Kind.Paused, view.NewLineCount > 0);
    }

    [TestMethod]
    [DoNotParallelize]
    public void TheOldestLinesOfAFullLog_AllocateNothing()
    {
        // The oldest lines go in some frames only. Then all rows change, and errors have a larger picture than others.
        var document = new LogDocument { Limit = 4 * Least };
        var random = new Random(1);
        for (var i = 0; i < 150; i++)
        {
            WriteSome();
        }

        var view = new LogView(document) { IsFollowing = false };
        using var app = Show(view, TestThreads.Two);
        var first = document[0].Number;
        for (var i = 0; i < 800; i++)
        {
            // After these, the memory for each picture has found its size.
            WriteFrame();
        }

        Assert.AreNotEqual(first, document[0].Number);
        Assert.AreEqual(0, view.ScrollPart.Offset.Y);
        Assert.AreEqual(0, app.AllocationsByThread(WriteFrame).Total);

        void WriteFrame()
        {
            WriteSome();
            app.Advance(s_frame);
        }

        void WriteSome()
        {
            for (var i = 0; i < 200; i++)
            {
                document.Add(random.Next(10) == 0 ? LogSeverity.Error : LogSeverity.Info, LogViewTests.Start, "network", "Wi-Fi: joined \"cedar\", channel 36");
            }
        }
    }

    [TestMethod]
    [DoNotParallelize]
    public void AFlood_ChangesNoRow_WhileSomebodyReads()
    {
        var view = Create(Kind.Paused);
        using var app = Show(view);
        app.Run(() => view.ScrollTo(view.ItemCount / 2, Motion.None));
        app.Advance(s_frame);
        var first = view.Rows.Rows[0].Index;
        var work = app.CountWork(() => Write(app, view.Document));
        Assert.AreEqual(first, view.Rows.Rows[0].Index);

        // Only the bar with the number is another one.
        Assert.IsLessThanOrEqualTo(12, work.Measured, $"{work}");
        Assert.IsLessThanOrEqualTo(4, work.RecordedGroups, $"{work}");
    }

    [TestMethod]
    [DoNotParallelize]
    public void AFlood_IsOneUpdateForEachFrame_AndMeasuresOnlyWhatIsSeen()
    {
        var view = Create(Kind.Following);
        using var app = Show(view);
        for (var i = 0; i < 20; i++)
        {
            Write(app, view.Document);
        }

        var rows = view.Rows.Rows.Length;
        Assert.IsTrue(rows is > 70 and < 130, $"{rows}");
        var work = app.CountWork(() =>
        {
            for (var i = 0; i < 10; i++)
            {
                Write(app, view.Document);
            }
        });
        Assert.AreEqual((10, 10), (work.Scenes, work.Frames), $"{work}");
        Assert.IsLessThanOrEqualTo(20, work.Rounds, $"{work}");
        Assert.IsLessThanOrEqualTo(10 * (rows + 20), work.Measured, $"{work}");
    }

    [TestMethod]
    [DoNotParallelize]
    public void OneNewLine_IsOneRow()
    {
        var view = new LogView(new LogDocument());
        LogViewTests.AddLines(view.Document, 5000);
        using var app = Show(view);
        LogViewTests.AddLines(view.Document, 1);
        app.Advance(s_frame);
        var work = app.CountWork(() =>
        {
            LogViewTests.AddLines(view.Document, 1);
            app.Advance(s_frame);
        });
        Assert.AreEqual(1, work.Frames, $"{work}");
        Assert.IsLessThanOrEqualTo(12, work.Measured, $"{work}");
        Assert.IsLessThanOrEqualTo(6, work.RecordedGroups, $"{work}");
    }

    [TestMethod]
    [DataRow(Kind.Following)]
    [DataRow(Kind.Wrapped)]
    public void ARowThatWasUsedForOtherLines_ShowsNothingOfThem(Kind kind)
    {
        // The last lines are the same in both, and one of the views has shown very many others before.
        var (used, fresh) = (Create(kind), Create(kind));
        var expected = Capture(fresh, static _ => { });
        var actual = Capture(used, app =>
        {
            for (var i = 0; i < 5; i++)
            {
                used.Document.Add(LogSeverity.Critical, DateTimeOffset.UnixEpoch, "secret", "\e[41;1;9msecret\e[0m secret " + new string('s', 5000));
                Write(app, used.Document);
            }
        });
        CollectionAssert.AreEqual(expected.Names, actual.Names);
        Assert.IsTrue(expected.Picture.Pixels.SequenceEqual(actual.Picture.Pixels));

        static (Bitmap Picture, string[] Names) Capture(LogView view, Action<TestApplication> act)
        {
            using var app = Show(view);
            act(app);
            for (var i = 0; i < 200; i++)
            {
                view.Document.Add(LogSeverity.Info, LogViewTests.Start, i % 2 == 0 ? "test" : "", string.Create(CultureInfo.InvariantCulture, $"Line {i}"));
            }

            app.Advance(s_frame);
            return (app.Capture(), [.. app.FindAll(Role.ListItem).Select(static row => row.Name!)]);
        }
    }

    private static LogView Create(Kind kind)
    {
        // Who reads in the middle must not lose the lines there.
        var document = new LogDocument { Limit = kind == Kind.Paused ? 64 * Least : 4 * Least };
        for (var i = 0; i < 20; i++)
        {
            Write(document);
        }

        var view = new LogView(document);
        switch (kind)
        {
            case Kind.Paused:
                view.IsFollowing = false;
                break;
            case Kind.Filtered:
                view.Filter(static line => (line.Number & 1) == 0);
                break;
            case Kind.Wrapped:
                view.Wrapping = TextWrapping.Wrap;
                break;
            case Kind.Searched:
                view.SearchText = "e";
                break;
        }

        return view;
    }

    private static TestApplication Show(LogView view, TestThreads threads = TestThreads.One)
        => new(() => new Window("Test") { Width = 1920, Height = 1080, Content = view }, new TestOptions { Threads = threads });

    private static void Write(TestApplication app, LogDocument document)
    {
        Write(document);
        app.Advance(s_frame);
    }

    private static void Write(LogDocument document)
    {
        for (var i = 0; i < LinesInFrame; i++)
        {
            document.Add((i % 50) == 0 ? LogSeverity.Error : LogSeverity.Info, LogViewTests.Start, "network", (i % 3) switch
            {
                0 => "Address 192.168.1.24 from the router, valid for 86400 seconds, and the next question comes after half of it",
                1 => "\e[32mok\e[0m \e[1mLayoutTests\e[0m.Grid_SharesItsRoom \e[90m[3 ms]\e[0m \e[7minverse\e[0m",
                _ => "Wi-Fi: joined \"cedar\", channel 36",
            });
        }
    }
}
