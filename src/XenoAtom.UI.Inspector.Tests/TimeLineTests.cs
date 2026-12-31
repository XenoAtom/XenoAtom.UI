// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Inspector.Views;
using XenoAtom.UI.Tests;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>The time line, with a running app and with frames that are the same in each run.</summary>
[TestClass]
public class TimeLineTests
{
    [TestMethod]
    public void AClickInTheApp_IsAFrameWithItsCause()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        Open(bench);
        app.Do(static test => test.Find("save").Click());
        bench.WaitUntil(() => bench.Session.Frames is { } frames && frames.Frames.Any(static frame => frame.Work?.Input is not null));

        var key = 0L;
        bench.App.Run(() => key = bench.Session.Frames!.Frames.Last(static frame => frame.Work?.Input is not null).Key);
        bench.App.Run(() => bench.Inspector.TimeLine.Select(key));
        bench.WaitUntil(() => bench.Session.Causes is { Changes.Count: > 0 });
        bench.App.Run(() =>
        {
            Assert.AreEqual(key, bench.Session.SelectedFrame);
            Assert.Contains(static line => line.Contains("13", StringComparison.Ordinal), bench.Session.Causes!.GetLines());
            Assert.IsNotEmpty(bench.Session.Causes.Groups);
        });
    }

    [TestMethod]
    public void AnAppAtRest_IsNotAskedAgain()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        Open(bench);
        bench.WaitUntil(() => bench.Session.Frames is not null);
        bench.RunFor(TimeSpan.FromMilliseconds(500));
        var version = Read(bench, static session => session.Frames!.Version);
        bench.RunFor(TimeSpan.FromMilliseconds(700));
        Assert.AreEqual(version, Read(bench, static session => session.Frames!.Version));
    }

    [TestMethod]
    public void AnAppThatEnds_TellsItsLastFrame()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        Open(bench);
        app.Do(static test => test.Find("save").Click());
        bench.WaitUntil(() => bench.Session.Frames is { Frames.Count: > 0 });

        // The app ends before it looks again whether there is something to tell.
        var scene = app.Do(static test =>
        {
            test.Resize(new SizeF64(test.Window.Size.Width + 40, test.Window.Size.Height));
            test.Advance(TimeSpan.FromMilliseconds(100));
            return test.Window.SceneNumber;
        });
        var end = Task.Run(app.Dispose);
        bench.WaitUntil(() => bench.Session.Link == LinkState.Ended && end.IsCompleted);
        Assert.AreEqual(scene, Read(bench, static session => session.Frames!.Frames[^1].Frame.Scene));

        // And what has led to it.
        bench.App.Run(() => bench.Inspector.TimeLine.Select(bench.Session.Frames!.Frames[^1].Key));
        bench.WaitUntil(() => bench.Session.Causes is { Changes.Count: > 0 });
    }

    [TestMethod]
    public void AnotherRunOfTheApp_BeginsAgain()
    {
        using var app = new WatchedApp("Shop", Shop.Create);
        using var bench = new InspectorBench(app);
        Open(bench);
        app.Do(static test => test.Find("save").Click());
        bench.WaitUntil(() => bench.Session.Frames is { Frames.Count: > 0 });
        app.Dispose();
        bench.WaitUntil(() => bench.Session.Link == LinkState.Ended);
        Assert.IsNotEmpty(Read(bench, static session => session.Frames!.Frames), "The frames stay after the end of the app.");

        using var next = new WatchedApp("Shop", Shop.Create);
        bench.SetApps(next);
        bench.WaitUntil(() => bench.Session.Apps.Any(other => other == next.Info));
        bench.App.Run(() => _ = bench.Session.ConnectAsync(next.Info));
        bench.WaitUntil(() => bench.Session.Link == LinkState.Connected && bench.Session.Frames is not null);
        next.Do(static test => test.Find("save").Click());
        bench.WaitUntil(() => bench.Session.Frames is { Frames.Count: > 0 });
    }

    [TestMethod]
    public void AClick_SelectsTheFrameUnderIt()
    {
        using var bench = CreateWithFrames(new SizeF64(1100, 600), Theme.Nocturne);
        var line = bench.Inspector.TimeLine.Line;
        var frames = Read(bench, static session => session.Frames!);
        long? clicked = null;
        bench.App.Run(() => line.Clicked += key => clicked = key);

        // The frame 38 ends where the newest one begins, and the newest one is at the right side.
        var x = 0.0;
        bench.App.Run(() => x = line.Size.Width - ((line.GetLastTime()!.Value - frames.GetPlace(37, frames.Frames[37].DrawStart + 300)) * line.Scale));
        var place = GetPlace(bench, x);
        bench.App.MovePointer(place);
        bench.App.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left });
        bench.App.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left });
        Assert.AreEqual(38, clicked);
        Assert.AreEqual(38, Read(bench, static session => session.SelectedFrame));
    }

    [TestMethod]
    public void TheWheel_GoesBackInTime_AndToTheNewestAgain()
    {
        using var bench = CreateWithFrames(new SizeF64(1100, 600), Theme.Nocturne);
        var line = bench.Inspector.TimeLine.Line;
        var node = bench.App.Find(Role.Image, "Time line");
        node.Wheel(0, -3);
        Assert.IsNotNull(Read(bench, _ => line.LastTime));
        for (var i = 0; i < 20; i++)
        {
            node.Wheel(0, -50);
        }

        Assert.IsGreaterThan(0, Read(bench, _ => line.LastTime)!.Value, "It ends at the oldest frame.");
        for (var i = 0; i < 20; i++)
        {
            node.Wheel(0, 50);
        }

        Assert.IsNull(Read(bench, _ => line.LastTime));
    }

    [TestMethod]
    public void AFrameThatEndsAfterTheNewest_CanBeShown()
    {
        using var bench = new InspectorBench(new SizeF64(1100, 600), Theme.Nocturne);
        var recording = Frames.CreateRecording();
        var late = new RecordedFrames("1", [], [Frames.Frame(1, 1, 100_000), Frames.Frame(2, 1, 116_667)], [new(1, 50_000)], []);
        bench.App.Run(() => _ = bench.Session.OpenAsync(recording with { Frames = [late] }));
        bench.WaitUntil(() => bench.Session.Tree.Roots.Count > 0);
        Open(bench);
        bench.WaitUntil(() => bench.Session.Frames is { Frames.Count: 2 });
        bench.App.Run(() => bench.Inspector.TimeLine.Select(1));
        var node = bench.App.Find(Role.Image, "Time line");
        node.Wheel(0, -3);
        bench.App.Run(() => bench.Inspector.TimeLine.Line.Zoom(2, 100));
        bench.App.Run(() => bench.Inspector.TimeLine.Select(2));
    }

    [TestMethod]
    public void AClickBeforeTheFirstFrame_DoesNothing()
    {
        using var bench = new InspectorBench(new SizeF64(1100, 600), Theme.Nocturne);
        bench.App.Run(() => _ = bench.Session.OpenAsync(Frames.CreateRecording() with { Frames = [new RecordedFrames("1", [Frames.Scene(1, 98_000)], [], [], [])] }));
        bench.WaitUntil(() => bench.Session.Tree.Roots.Count > 0);
        Open(bench);
        bench.WaitUntil(() => bench.Session.Frames is { Version: > 0 });
        bench.App.Find(Role.Image, "Time line").Click();
        Assert.IsNull(Read(bench, static session => session.SelectedFrame));
    }

    [TestMethod]
    public void AnotherRecording_BeginsAtItsNewestFrame()
    {
        using var bench = CreateWithFrames(new SizeF64(1100, 600), Theme.Nocturne);
        bench.App.Find(Role.Image, "Time line").Wheel(0, -3);
        Assert.IsNotNull(Read(bench, _ => bench.Inspector.TimeLine.Line.LastTime));
        bench.App.Run(() => _ = bench.Session.OpenAsync(Frames.CreateRecording(isLong: true)));
        bench.WaitUntil(() => bench.Session.Frames is { Frames.Count: 240 });
        Assert.IsNull(Read(bench, _ => bench.Inspector.TimeLine.Line.LastTime));
    }

    [TestMethod]
    public void AZoom_KeepsThePlaceUnderThePointer_AtTheOldestFrame()
    {
        using var bench = CreateWithFrames(new SizeF64(1100, 600), Theme.Nocturne);
        var line = bench.Inspector.TimeLine.Line;
        bench.App.Run(() =>
        {
            line.Center(5);
            var before = line.LastTime!.Value - ((line.Size.Width - 300) / line.Scale);
            line.Zoom(2, 300);
            Assert.AreEqual(before, line.LastTime!.Value - ((line.Size.Width - 300) / line.Scale), 1);
        });
    }

    [TestMethod]
    [DataRow(1100, true)]
    [DataRow(1100, false)]
    [DataRow(720, true)]
    [DataRow(400, false)]
    public void Views(int width, bool isDark)
    {
        using var bench = CreateWithFrames(new SizeF64(width, 640), isDark ? Theme.Nocturne : Theme.Aubade);
        SelectFrame(bench, 34);
        bench.App.Verify($"{width}.{(isDark ? "dark" : "light")}");
    }

    [TestMethod]
    public void LargeTexts()
    {
        using var bench = CreateWithFrames(new SizeF64(1100, 700), Theme.Aubade with { TextScale = 1.5 });
        SelectFrame(bench, 28);
        bench.App.Verify();
    }

    private static T Read<T>(InspectorBench bench, Func<InspectorSession, T> get)
    {
        var value = default(T)!;
        bench.App.Run(() => value = get(bench.Session));
        return value;
    }

    private static PointF64 GetPlace(InspectorBench bench, double x)
    {
        var bounds = bench.App.Find(Role.Image, "Time line").Bounds;
        return new PointF64(bounds.Left + x, bounds.Top + 40);
    }

    private static void Open(InspectorBench bench) => bench.App.PressKey(Key.L, KeyModifiers.Control);

    private static void SelectFrame(InspectorBench bench, long key)
    {
        bench.App.Run(() => bench.Inspector.TimeLine.Select(key));
        bench.WaitUntil(() => bench.Session.Causes is not null);
        bench.App.FinishMotion();
    }

    /// <summary>Creates the window with the recording of <see cref="Frames"/>.</summary>
    private static InspectorBench CreateWithFrames(SizeF64 size, Theme theme)
    {
        var bench = new InspectorBench(size, theme);
        bench.App.Run(() => _ = bench.Session.OpenAsync(Frames.CreateRecording()));
        bench.WaitUntil(() => bench.Session.Tree.Roots.Count > 0);
        Open(bench);
        bench.WaitUntil(() => bench.Session.Frames is { Frames.Count: > 0 });
        return bench;
    }
}
