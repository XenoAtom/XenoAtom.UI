// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive.Inspection;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>
/// A visual notifies the phases of the framework itself, so nobody remembers these reads. All others have to be remembered: a computed value, a run of the
/// app, and a phase of a visual that has nothing to do with it.
/// </summary>
[TestClass]
public sealed partial class NotifyTests
{
    [TestMethod]
    public void PhasesOfTheFramework_AreNotRemembered()
    {
        var probe = new Probe(10, 10);
        using var app = Show(new VStack(probe, new TextBlock("text")) { Spacing = 3 });
        var runs = new List<Run>();
        using (var listener = new Runs(runs))
        {
            // Everything runs again.
            app.FindWindow("Test").SetScale(2);
        }

        Assert.IsTrue(runs.Count > 5);
        var reads = runs.SelectMany(static run => ReactiveInspector.GetReads(run)).Where(static read => read.Owner is Visual and not Window).Select(static read => read.Accessor.Name).Distinct().Order();
        Assert.AreEqual("Fill Wanted", string.Join(' ', reads), "Only the properties that the probe itself has added.");
    }

    [TestMethod]
    public void ComputedValue_FollowsThePropertiesOfAVisual()
    {
        var probe = new Probe(10, 10);
        var wide = new Computed<string>(() => $"{probe.Width} {probe.Margin.Left} {probe.IsVisible} {probe.Size.Width}");
        var text = new TextBlock(() => wide.Value);
        using var app = Show(new VStack(probe, text));
        Assert.AreEqual("NaN 0 True 10", GetText(app));
        probe.Width = 30;
        app.Turn();
        Assert.AreEqual("30 0 True 30", GetText(app));
        probe.Margin = new InsetsF64(4);
        app.Turn();
        Assert.AreEqual("30 4 True 30", GetText(app));
        probe.IsVisible = false;
        app.Turn();
        Assert.AreEqual("30 4 False 0", GetText(app));
    }

    [TestMethod]
    public void RunOfTheApp_FollowsThePropertiesOfAVisual()
    {
        var probe = new Probe(10, 10);
        using var app = Show(new VStack(probe));
        var seen = new List<double>();
        var run = app.Application.Queue.Add(() => seen.Add(probe.Position.X + probe.Size.Height));
        app.Turn();
        probe.Wanted = new SizeF64(10, 20);
        app.Turn();
        probe.Margin = new InsetsF64(5, 0);
        app.Turn();
        run.Dispose();
        probe.Wanted = new SizeF64(10, 30);
        app.Turn();
        CollectionAssert.AreEqual(new double[] { 10, 20, 25 }, seen);
    }

    /// <summary>A panel that uses the size of a visual that is somewhere else.</summary>
    [TestMethod]
    public void PhaseOfAnotherVisual_IsRemembered()
    {
        var probe = new Probe(10, 10);
        var follower = new Follower(probe);
        using var app = Show(new HStack(new VStack(probe), new VStack(follower)));
        Assert.AreEqual(new SizeF64(10, 5), follower.Size);
        probe.Width = 40;
        app.Turn();
        Assert.AreEqual(new SizeF64(40, 5), follower.Size);
        probe.Margin = new InsetsF64(0, 7, 0, 0);
        app.Turn();
        Assert.AreEqual(new SizeF64(40, 12), follower.Size);
    }

    /// <summary>The run of a panel is notified of its visuals. When one goes to another panel, the first one reads it like a stranger.</summary>
    [TestMethod]
    public void VisualThatMoves_IsHeardByItsNewPanel()
    {
        var probe = new Probe(10, 10);
        var (first, second) = (new Watcher(probe), new VStack());
        using var app = Show(new HStack(first, second));
        first.Add(probe);
        app.Turn();
        Assert.AreEqual(10, first.Size.Width);
        probe.Width = 20;
        app.Turn();
        Assert.AreEqual(20, first.Size.Width, "It is in the panel, which is notified.");

        first.Remove(probe);
        second.Add(probe);
        app.Turn();
        Assert.AreEqual((20, 20), (first.Size.Width, second.Size.Width));
        probe.Width = 35;
        app.Turn();
        Assert.AreEqual((35, 35), (first.Size.Width, second.Size.Width), "It is not notified any more, so the read is remembered.");

        second.Remove(probe);
        app.Turn();
        probe.Width = 50;
        app.Turn();
        Assert.AreEqual((50, 0), (first.Size.Width, second.Size.Width), "The visual is in no window.");
        first.Add(probe);
        app.Turn();
        probe.Width = 60;
        app.Turn();
        Assert.AreEqual(60, first.Size.Width);
    }

    [TestMethod]
    public void BoundProperty_FollowsItsSource()
    {
        var (width, margin, isVisible) = (new State<double>(10), new State<double>(1), new State<bool>(true));
        var probe = new Probe(5, 5).Width(width).Margin(() => new InsetsF64(margin.Value)).IsVisible(isVisible);
        var below = new Probe(5, 5);
        using var app = Show(new VStack(probe, below));
        width.Value = 20;
        margin.Value = 3;
        app.Turn();
        Assert.AreEqual((20, 11), (probe.Size.Width, below.Position.Y));
        isVisible.Value = false;
        app.Turn();
        Assert.AreEqual(0, below.Position.Y);
        isVisible.Value = true;
        probe.Bind.Width.Unbind();
        app.Turn();
        width.Value = 90;
        app.Turn();
        Assert.AreEqual((20, 11), (probe.Size.Width, below.Position.Y));
        probe.Width = 25;
        app.Turn();
        Assert.AreEqual(25, probe.Size.Width);
    }

    /// <summary>The inspection says which property was the reason, although nobody has remembered the read.</summary>
    [TestMethod]
    public void Listener_HearsTheReason()
    {
        var probe = new Probe(10, 10);
        using var app = Show(new VStack(probe));
        var reasons = new List<string>();
        using (new Runs(null, (run, reason) => reasons.Add($"{run}: {reason}")))
        {
            probe.Width = 20;
        }

        Assert.AreEqual("Measure Probe: Probe.Width, Measure VStack: Probe.Width, Arrange VStack: Probe.Width", string.Join(", ", reasons.Distinct()));
    }

    private static string? GetText(TestApplication app) => app.Find(Accessibility.Role.Text).Name;

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 300, Height = 200, Content = content });

    private sealed class Follower(Visual other) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(double.IsNaN(other.Width) ? 10 : other.Width, 5 + other.Margin.Top));
    }

    /// <summary>As wide as a visual says, which can be in it or not.</summary>
    private sealed class Watcher(Visual watched) : Panel
    {
        protected override SizeHints OnMeasure(MeasureContext context)
        {
            base.OnMeasure(context);
            return new SizeHints(new SizeF64(double.IsNaN(watched.Width) ? 10 : watched.Width, 10));
        }
    }

    /// <summary>What a group has recorded is still right when something around it hides it, and is shown again later.</summary>
    [TestMethod]
    public void GroupInAHiddenPanel_IsNotRecordedAgain()
    {
        var inner = new VStack([.. Enumerable.Range(0, 24).Select(static _ => new Probe(10, 5))]);
        var outer = new VStack(inner);
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 300, Content = outer });
        var group = inner.Group!;
        Assert.AreSame(inner, group.Root);
        Assert.IsFalse(ReactiveInspector.GetReads(group).Any(static read => read.ToString().Contains(nameof(Visual.IsVisible), StringComparison.Ordinal)));

        var woken = new List<Run>();
        using (new Runs(woken))
        {
            outer.IsVisible = false;
            app.Turn();
            outer.IsVisible = true;
            app.Turn();
        }

        CollectionAssert.DoesNotContain(woken, group);
    }

    [TestMethod]
    public void HiddenPopup_ShowsNothingInItsWindow()
    {
        var anchor = new Probe(40, 20);
        using var app = new TestApplication(() => new Window("Test") { Width = 100, Height = 100, Content = anchor });
        var layer = new Layer { Content = new VStack(new TextBlock("Popup")) { Width = 150, Height = 150 }, Anchor = anchor, Side = PopupSide.Bottom };
        layer.Open(anchor);
        app.Turn();
        Assert.IsTrue(layer.HasWindow);
        Assert.AreNotEqual(0, layer.View!.Scenes.Front.Nodes.Length);

        layer.IsVisible = false;
        app.Turn();
        Assert.AreEqual(0, layer.View!.Scenes.Front.Nodes.Length);

        layer.IsVisible = true;
        app.Turn();
        Assert.AreNotEqual(0, layer.View!.Scenes.Front.Nodes.Length);
    }

    private sealed class Runs : ChangeListener, IDisposable
    {
        private readonly List<Run>? _runs;
        private readonly Action<Run, RunInvalidation>? _woken;

        public Runs(List<Run>? runs, Action<Run, RunInvalidation>? woken = null)
        {
            (_runs, _woken) = (runs, woken);
            Start();
        }

        public void Dispose() => Stop();

        protected override void OnWritten(Binding value, Run? writer)
        {
        }

        protected override void OnWoken(Run run, in RunInvalidation reason)
        {
            _runs?.Add(run);
            _woken?.Invoke(run, reason);
        }
    }
}
