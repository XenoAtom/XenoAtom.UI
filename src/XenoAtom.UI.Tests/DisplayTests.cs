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

/// <summary>What only shows something: a plate, a group, a line, a lamp, progress and a spinner.</summary>
[TestClass]
public sealed class DisplayTests
{
    private static readonly StateSheetOptions s_sheet = new()
    {
        Scale = 1,
        Densities = [Density.Regular],
        Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato, Theme.Nocturne with { TextScale = 2 }],
        Skins = [Skin.Default, new DraftSkin()],
        States = [ControlState.Normal, new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft)],
    };

    [TestMethod]
    public void Rule_KeepsTheContract()
    {
        ControlContract.Verify(static () => new Rule());
        ControlContract.Verify(static () => new Rule { IsVertical = true });
    }

    [TestMethod]
    public void Group_KeepsTheContract()
    {
        ControlContract.Verify(static () => new Group("Sound", new VStack("Output", new Button("Test"))), new ContractOptions { Change = static group => ((Group)group).Title = ((Group)group).Title == "Sound" ? "Music" : "Sound" });
        ControlContract.Verify(static () => new Group(null, new Button("Test")));
    }

    [TestMethod]
    public void Lamp_KeepsTheContract()
    {
        ControlContract.Verify(static () => new Lamp("Running", LampState.Ok), new ContractOptions { Change = static lamp => ((Lamp)lamp).State = ((Lamp)lamp).State == LampState.Ok ? LampState.Fault : LampState.Ok });
        ControlContract.Verify(static () => new Lamp { Name = "Busy", State = LampState.Busy });
    }

    [TestMethod]
    public void ProgressBar_KeepsTheContract()
    {
        ControlContract.Verify(static () => new ProgressBar { Name = "Copying", Value = .4 }, new ContractOptions { Change = static bar => ((ProgressBar)bar).Value = ((ProgressBar)bar).Value == .4 ? .6 : .4 });
        ControlContract.Verify(static () => new ProgressBar { Name = "Waiting" });
    }

    [TestMethod]
    public void Spinner_KeepsTheContract() => ControlContract.Verify(static () => new Spinner { Name = "Loading" });

    [TestMethod]
    public void Rule_LooksLikeTimbre() => StateSheet.Capture(
        static () => new VStack("Sound", new Rule(), new HStack("Left", new Rule { IsVertical = true }, "Right") { Spacing = 8 }) { Spacing = 8, Width = 120 }, s_sheet).Verify();

    [TestMethod]
    public void Group_LooksLikeTimbre() => StateSheet.Capture(static () => new Group("Sound", new VStack("Built-in output", new Button("Test")) { Spacing = 8 }) { Width = 160 }, s_sheet).Verify();

    [TestMethod]
    public void Lamp_LooksLikeTimbre() => StateSheet.Capture(
        static () => new VStack(new Lamp("Stopped", LampState.Off), new Lamp("Running", LampState.Ok), new Lamp("Starting", LampState.Busy), new Lamp("Slow", LampState.Caution), new Lamp("Failed", LampState.Fault)) { Spacing = 6 },
        s_sheet).Verify();

    [TestMethod]
    public void ProgressBar_LooksLikeTimbre() => StateSheet.Capture(
        static () => new VStack(new ProgressBar { Value = 0 }, new ProgressBar { Value = .01 }, new ProgressBar { Value = .64 }, new ProgressBar { Value = 1 }, new ProgressBar { Value = .3, IsFailed = true }, new ProgressBar(), new ProgressBar { IsFailed = true }) { Spacing = 10, Width = 160 },
        s_sheet with { States = [.. s_sheet.States, new("In the middle", static (app, _) => app.Advance(TimeSpan.FromMilliseconds(700)))] }).Verify();

    [TestMethod]
    public void Spinner_LooksLikeTimbre() => StateSheet.Capture(
        static () => new HStack(new Spinner(), "Reading the packages") { Spacing = 8 },
        s_sheet with { States = [ControlState.Normal, new("Seen", static (app, _) => app.Advance(TimeSpan.FromMilliseconds(260))), new("Right to left", static (app, _) =>
        {
            app.Window.FlowDirection = FlowDirection.RightToLeft;
            app.Advance(TimeSpan.FromMilliseconds(260));
        })] }).Verify();

    [TestMethod]
    public void Plate_WithTheKeyboard_IsLit()
    {
        var (first, second) = (new Plate(new Button("One")).FocusScope(FocusScope.Pane), new Plate(new Button("Two")).FocusScope(FocusScope.Pane));
        var alone = new Plate(new Button("Three"));
        using var app = TestApplication.Show(new HStack(first, second, alone) { Spacing = 8, Padding = new InsetsF64(8) });
        app.Activate();
        Assert.IsFalse(first.IsLit || second.IsLit || alone.IsLit);
        app.PressKey(Key.Tab);
        Assert.IsTrue(first.IsLit);
        app.Verify("First");
        app.PressKey(Key.F6);
        Assert.IsTrue(second.IsLit && !first.IsLit);
        app.ChangeState(app.Window.State & ~WindowState.Active);
        app.Turn();
        Assert.IsFalse(second.IsLit);
        app.Activate();
        app.Turn();
        Assert.IsTrue(second.IsLit);
        app.Find(Role.Button, "Three").Focus();
        Assert.IsFalse(second.IsLit || alone.IsLit);
    }

    [TestMethod]
    public void Group_NamesWhatIsInIt()
    {
        var title = new State<string?>("Sound");
        using var app = TestApplication.Show(new Group { Content = new Button("Test") }.Title(() => title.Value));
        var group = app.Find(Role.Group);
        Assert.AreEqual("Sound", group.Name);
        title.Value = "Music";
        app.Turn();
        Assert.AreEqual("Music", group.Name);
        title.Value = null;
        app.Turn();
        Assert.IsNull(group.Name);
        Assert.AreEqual(0, app.Find(Role.Button, "Test").Bounds.Top - group.Bounds.Top);
    }

    [TestMethod]
    public void Lamp_SaysItsState()
    {
        var lamp = new Lamp("Starting", LampState.Busy);
        using var app = TestApplication.Show(lamp);
        var node = app.Find(Role.Status);
        Assert.AreEqual("Starting", node.Name);
        Assert.IsTrue(node.States.HasFlag(SemanticStates.Busy));
        (lamp.Text, lamp.State) = ("Running", LampState.Ok);
        app.Turn();
        Assert.AreEqual("Running", node.Name);
        Assert.IsFalse(node.States.HasFlag(SemanticStates.Busy));
    }

    [TestMethod]
    public void ProgressBar_SaysHowFarItIs()
    {
        var bar = new ProgressBar { Name = "Copying" };
        using var app = TestApplication.Show(bar);
        var node = app.Find(Role.ProgressBar, "Copying");
        Assert.IsTrue(node.States.HasFlag(SemanticStates.Busy));
        foreach (var (value, text) in new (double, string)[] { (.999, "99 %"), (1, "100 %"), (-3, "0 %"), (7, "100 %"), (.29, "29 %") })
        {
            bar.Value = value;
            app.Turn();
            Assert.AreEqual(text, node.Value);
            Assert.IsFalse(node.States.HasFlag(SemanticStates.Busy));
        }

        bar.Value = double.NaN;
        app.Turn();
        Assert.IsNull(bar.Done);
        bar.IsFailed = true;
        app.Turn();
        Assert.IsTrue(node.States.HasFlag(SemanticStates.Invalid) && !node.States.HasFlag(SemanticStates.Busy));
    }

    [TestMethod]
    public void WhatMoves_LeavesTheAppAlone_AndDrawsNothingWhileNobodySeesIt()
    {
        var bar = new ProgressBar { Name = "Waiting" };
        var spinner = new Spinner();
        var place = new VStack(bar, spinner);
        var viewer = new ScrollViewer(new VStack(place, new Probe(20, 800))) { Height = 100 };
        using var app = TestApplication.Show(viewer);
        app.Advance(TimeSpan.FromSeconds(1));
        var seen = Count();

        // The bar runs in each refresh of the display. Nothing is measured or recorded again.
        Assert.IsTrue(seen.Frames is 60 or 61, $"{seen}");
        Assert.AreEqual((0, 0, 0), (seen.Scenes, seen.Measured, seen.RecordedGroups));

        bar.Value = .5;
        app.Turn();
        app.FinishMotion();

        // The spinner alone does so too, and the application sleeps.
        seen = Count();
        Assert.IsTrue(seen.Frames is 60 or 61, $"{seen}");
        Assert.AreEqual((0, 0, 0), (seen.Scenes, seen.Measured, seen.RecordedGroups));
        bar.Value = null;
        place.IsVisible = false;
        app.Turn();
        Assert.AreEqual(0, Count().Frames);
        place.IsVisible = true;
        app.Turn();
        Assert.IsGreaterThan(0, Count().Frames);
        app.Run(() => viewer.Offset = new PointF64(0, 400));
        app.FinishMotion();
        Assert.AreEqual(0, Count().Frames);

        WorkCount Count() => app.CountWork(() => app.Advance(TimeSpan.FromSeconds(1)));
    }

    [TestMethod]
    public void WithReducedMotion_NothingMoves()
    {
        using var app = new TestApplication(static () => new Window("Test") { Content = new ProgressBar() }, new TestOptions { SystemSettings = new() { HasReducedMotion = true } });
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(0, app.CountWork(() => app.Advance(TimeSpan.FromSeconds(3))).Frames);
    }

    [TestMethod]
    public void AHiddenSpinner_DrawsNothing_AndWaitsItsMomentWhenItIsSeen()
    {
        var spinner = new Spinner { Name = "Loading", IsVisible = false };
        using var app = TestApplication.Show(new VStack(spinner));
        var frames = app.FrameCount;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual((frames, false), (app.FrameCount, spinner.IsShown));
        spinner.IsVisible = true;
        app.Turn();
        Assert.IsFalse(spinner.IsShown);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsTrue(spinner.IsShown);
    }

    [TestMethod]
    public void ProgressBar_IsNotDone_BeforeItIs()
    {
        var bar = new ProgressBar { Name = "Copying", Value = Math.BitDecrement(1.0) };
        using var app = TestApplication.Show(bar);
        Assert.AreEqual("99 %", app.Find(Role.ProgressBar).Node.Value);
        bar.Value = 1;
        app.Turn();
        Assert.AreEqual("100 %", app.Find(Role.ProgressBar).Node.Value);
    }

    [TestMethod]
    public void ASpinnerThatIsHiddenInItsFirstMoment_WakesNobody()
    {
        var spinner = new Spinner { Name = "Loading" };
        using var app = TestApplication.Show(new VStack(spinner));
        app.Advance(TimeSpan.FromMilliseconds(50));
        spinner.IsVisible = false;
        app.Turn();
        var frames = app.FrameCount;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual((frames, false), (app.FrameCount, spinner.IsShown));
        spinner.IsVisible = true;
        app.Turn();
        app.Advance(TimeSpan.FromMilliseconds(100));
        Assert.IsFalse(spinner.IsShown);
        app.Advance(TimeSpan.FromMilliseconds(200));
        Assert.IsTrue(spinner.IsShown);
    }

    [TestMethod]
    public void Spinner_WaitsAMomentBeforeItIsSeen_EachTime()
    {
        var spinner = new Spinner();
        var stack = new VStack(spinner);
        using var app = TestApplication.Show(stack);
        Assert.IsFalse(spinner.IsShown);
        app.Advance(TimeSpan.FromMilliseconds(260));
        Assert.IsTrue(spinner.IsShown);
        stack.Remove(spinner);
        app.Turn();
        stack.Add(spinner);
        app.Turn();
        Assert.IsFalse(spinner.IsShown);

        // One that has left does not wake the app later.
        stack.Remove(spinner);
        app.Turn();
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsFalse(spinner.IsShown);
    }
}
