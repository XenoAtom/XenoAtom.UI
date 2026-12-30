// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Scenes;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What comes, what goes, and rows that move.</summary>
[TestClass]
public sealed class TransitionTests
{
    private static readonly TimeSpan s_half = TimeSpan.FromMilliseconds(250);

    private readonly State<bool> _isOpen = new(false);

    [TestMethod]
    public void If_FadesInAndOut()
    {
        using var app = Show(new If(_isOpen, static () => new Probe(20, 20) { Fill = ThemeColor.Ink }).Transition(Transition.Fade, Motion.Quarter));
        var empty = GetPixel(app, 10, 10);
        _isOpen.Value = true;
        app.Turn();
        AssertNear(empty, GetPixel(app, 10, 10), 40);
        app.Advance(s_half);
        var half = GetPixel(app, 10, 10);
        app.Advance(TimeSpan.FromSeconds(1));
        var full = GetPixel(app, 10, 10);
        Assert.IsTrue(half > empty + 40 && half < full - 20, $"{empty} {half} {full}");
        var frames = app.FrameCount;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(frames, app.FrameCount);

        _isOpen.Value = false;
        app.Turn();
        AssertNear(full, GetPixel(app, 10, 10), 20);
        app.Advance(s_half);
        AssertNear(half, GetPixel(app, 10, 10), 20);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(empty, GetPixel(app, 10, 10));
        frames = app.FrameCount;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(frames, app.FrameCount);
    }

    [TestMethod]
    public void WhatLeaves_IsGoneForEverybodyButTheEye()
    {
        var clicks = 0;
        var isOpen = new State<bool>(true);
        using var app = Show(new VStack(new If(isOpen, () => new Button("Go").Click(() => clicks++)).Transition(Transition.Fade, Motion.Quarter), new Button("Below")));
        var place = app.Find(Role.Button, "Go").Bounds;
        isOpen.Value = false;
        app.Turn();
        Assert.IsEmpty(app.FindAll(Role.Button, "Go"));
        Assert.AreEqual(place.Top, app.Find(Role.Button, "Below").Bounds.Top, "Its room is free at once.");
        app.MovePointer(place.Center);
        app.Find(Role.Button, "Below").Click();
        Assert.AreEqual(0, clicks);
    }

    [TestMethod]
    public void WhatLeaves_SurvivesOtherScenes_AndIsForgotten()
    {
        var other = new Probe(10, 10) { HorizontalAlignment = HorizontalAlignment.End };
        var isOpen = new State<bool>(true);
        var content = new If(isOpen, static () => new VStack(new Probe(20, 20) { Fill = ThemeColor.Ink }.Animate(Motion.Eighth), new Button("Go"))).Transition(Transition.Fade.And(Transition.Slide(0, 30)), Motion.Quarter);
        using var app = Show(new ZStack(content, other));
        var full = GetPixel(app, 10, 5);
        isOpen.Value = false;
        app.Turn();
        for (var i = 0; i < 10; i++)
        {
            other.Fill = i % 2 == 0 ? ThemeColor.Ink : ThemeColor.Accent;
            app.Turn();
            app.Advance(TimeSpan.FromMilliseconds(20));
        }

        // It is lower now, and half gone.
        var lower = GetPixel(app, 2, 30);
        Assert.IsTrue(lower < full - 30 && lower > 60, $"{lower} {full}");
        app.Advance(TimeSpan.FromSeconds(2));
        other.Fill = ThemeColor.Fault;
        app.Turn();
        Assert.IsEmpty(app.Window.Motions.Find(content.Number)!.Leaving!);
        Assert.IsTrue(View(app).Scenes.Front.Groups.ToArray().All(static group => !group.IsLeaving));
    }

    [TestMethod]
    public void WhatComesBack_TurnsWhereItIs()
    {
        var isOpen = new State<bool>(true);
        var probe = new Probe(20, 20) { Fill = ThemeColor.Ink };
        using var app = Show(new If(isOpen, () => probe) { KeepsContent = true }.Transition(Transition.Fade.And(Transition.Slide(100, 0)), Motion.Quarter));
        isOpen.Value = false;
        app.Turn();
        app.Advance(TimeSpan.FromMilliseconds(150));
        isOpen.Value = true;
        app.Turn();
        var place = probe.GetSeenBounds().Left;
        Assert.IsTrue(place is > 20 and < 95, $"{place}");
        app.Advance(TimeSpan.FromSeconds(3));
        Assert.AreEqual(0, probe.GetSeenBounds().Left);
        Assert.HasCount(2, View(app).Scenes.Front.Groups.ToArray());
    }

    [TestMethod]
    public void ContentOfANewStructure_IsThereAtOnce()
    {
        var isOuterOpen = new State<bool>(false);
        using var app = Show(new If(isOuterOpen, static () => new If(new State<bool>(true), static () => new Probe(20, 20) { Fill = ThemeColor.Ink }).Transition(Transition.Fade, Motion.Quarter)));
        var empty = GetPixel(app, 10, 10);
        isOuterOpen.Value = true;
        app.Turn();
        Assert.IsGreaterThan(empty + 100, GetPixel(app, 10, 10));
        Assert.IsFalse(View(app).IsMoving);
    }

    [TestMethod]
    public void Rows_GlideComeAndGo()
    {
        var rows = new BindableList<int>([1, 2, 3]);
        var visuals = new Dictionary<int, Probe>();
        using var app = Show(new ForEach<int, int>(rows, static row => row, row => visuals[row.Value] = new Probe(20, 20)).Animate(Motion.Eighth).Transition(Transition.Fade, Motion.Eighth));
        rows.Move(2, 0);
        rows.Remove(1);
        rows.Add(4);
        app.Turn();
        app.Advance(TimeSpan.FromMilliseconds(60));
        Assert.AreEqual(0, visuals[3].Position.Y);
        Assert.IsTrue(visuals[3].GetSeenBounds().Top is > 5 and < 38, $"{visuals[3].GetSeenBounds()}");
        var groups = View(app).Scenes.Front.Groups.ToArray();
        Assert.HasCount(5, groups, "The list, three rows, and one that leaves.");
        Assert.AreEqual(1, groups.Count(static group => group.IsLeaving));
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.AreEqual(0, visuals[3].GetSeenBounds().Top);
        Assert.IsFalse(View(app).IsMoving);
    }

    [TestMethod]
    public void ReducedMotion_OnlyFades()
    {
        var probe = new Probe(20, 20) { Fill = ThemeColor.Ink };
        using var app = Show(new If(_isOpen, () => probe).Transition(Transition.Slide(100, 0), Motion.Quarter));
        app.System.HasReducedMotion = true;
        var empty = GetPixel(app, 10, 10);
        _isOpen.Value = true;
        app.Turn();
        app.Advance(s_half);
        Assert.AreEqual(0, probe.GetSeenBounds().Left);
        var half = GetPixel(app, 10, 10);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsTrue(half > empty + 30 && half < GetPixel(app, 10, 10) - 20);
    }

    [TestMethod]
    public void ASecret_DoesNotStay()
    {
        var isOpen = new State<bool>(true);
        using var app = Show(new If(isOpen, static () => new VStack(new Secret { Semantics = new Semantics { Role = Role.PasswordBox, IsSecret = true } }, new Probe(20, 20))).Transition(Transition.Fade, Motion.Quarter));
        isOpen.Value = false;
        app.Turn();
        Assert.IsFalse(View(app).IsMoving);
        Assert.HasCount(1, View(app).Scenes.Front.Groups.ToArray());
    }

    [TestMethod]
    public void Growing_StaysInTheMiddle()
    {
        var probe = new Probe(40, 20);
        using var app = Show(new If(_isOpen, () => probe).Transition(Transition.Grow(.5), Motion.Quarter));
        _isOpen.Value = true;
        app.Turn();
        app.Advance(TimeSpan.FromMilliseconds(100));
        var bounds = probe.GetSeenBounds();
        Assert.IsTrue(bounds.Width is > 20 and < 39, $"{bounds}");
        Assert.AreEqual(20, bounds.Center.X, 1e-9);
        Assert.AreEqual(10, bounds.Center.Y, 1e-9);
        Assert.AreEqual(bounds.Width / 2, bounds.Height, 1e-9);

        // The pointer finds it with its present size.
        var scene = View(app).Scenes.Shown;
        Assert.AreEqual(bounds.Left, scene.GetShownBounds(new SceneArea(scene.FindGroup(probe.Number), probe.Bounds)).Left, 1e-9);
    }

    [TestMethod]
    public void ALayer_ComesAndGoes()
    {
        using var app = Show(new Button("Menu"));
        var layer = new Layer { Content = new Probe(40, 40) { Fill = ThemeColor.Ink }, Anchor = app.Window.Content };
        layer.SetTransition(Transition.Fade.And(Transition.Slide(0, -4)), Motion.Sixteenth, Motion.Grace);
        app.Run(() => layer.Open(app.Window.Content!));
        var place = layer.Content.GetPositionInWindow();
        var (x, y) = ((int)place.X + 20, (int)place.Y + 20);
        app.Advance(TimeSpan.FromMilliseconds(50));
        var half = GetPixel(app, x, y);
        app.Advance(TimeSpan.FromSeconds(1));
        var full = GetPixel(app, x, y);
        app.Run(layer.Close);
        Assert.IsFalse(layer.IsOpen);
        app.Advance(TimeSpan.FromMilliseconds(20));
        var leaving = GetPixel(app, x, y);
        app.Advance(TimeSpan.FromSeconds(1));
        var empty = GetPixel(app, x, y);
        Assert.IsTrue(empty < half && half < full && empty < leaving && leaving < full, $"{empty} {half} {full} {leaving}");
        app.Turn();
        Assert.IsFalse(View(app).IsMoving);
    }

    [TestMethod]
    public void PictureOfSomebodyElse_IsTheSame()
    {
        // The inspector makes copies of the scene while things come and go, also one without secrets.
        var rows = new BindableList<int>([1, 2, 3, 4]);
        var secret = new Secret { Semantics = new Semantics { Role = Role.PasswordBox, IsSecret = true } };
        using var app = Show(new VStack(new ForEach<int, int>(rows, static row => row, static row => new Button($"{row.Value}")).Animate(Motion.Eighth).Transition(Transition.Fade, Motion.Eighth),
            secret));
        for (var i = 0; i < 12; i++)
        {
            rows.RemoveAt(1);
            rows.Insert(i % 3, 10 + i);
            app.Turn();
            app.Advance(TimeSpan.FromMilliseconds(40));
            var picture = app.Inspector.Render(new PictureRequest { ShowSecrets = true }).Bitmap!;
            var covered = app.Inspector.Render(default).Bitmap!;
            var bounds = BitmapComparison.Compare(picture, covered).Bounds;
            var place = secret.GetSeenBounds();
            Assert.IsTrue(bounds.Left >= place.Left && bounds.Top >= place.Top && bounds.Right <= place.Right && bounds.Bottom <= place.Bottom, $"{bounds} {place}");
        }
    }

    [TestMethod]
    public void BadTransitions_Throw()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => Transition.Slide(double.NaN, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => Transition.Slide(0, double.PositiveInfinity));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => Transition.Grow(-1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => Transition.Grow(double.NaN));
        Assert.AreEqual(1, Transition.None.Scale);
        Assert.AreEqual(Transition.None, Transition.None.And(Transition.Slide(0, 0)));
    }

    private static WindowView View(TestApplication app) => app.Window.View!;

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 200, Height = 150, Content = content }, scale: 1);

    /// <summary>Gets how bright a pixel is. In the dark theme the ink is bright.</summary>
    private static int GetPixel(TestApplication app, int x, int y)
    {
        var bitmap = app.Capture(new CaptureOptions { ShowSecrets = true });
        return bitmap.Pixels[(y * bitmap.Stride) + (x * 4) + 1];
    }

    private static void AssertNear(int expected, int actual, int delta) => Assert.AreEqual(expected, actual, delta);

    private sealed class Secret : Visual
    {
        public Semantics Semantics { get; init; }

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(10, 10));

        protected internal override void Describe(ref Semantics semantics) => semantics = Semantics;
    }
}
