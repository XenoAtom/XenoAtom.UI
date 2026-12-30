// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Renderers that are made of visuals, what a renderer keeps, and the parts of a skin for libraries.</summary>
[TestClass]
public sealed class ComposedRendererTests
{
    [TestMethod]
    public void Button_StaysOneControl()
    {
        var clicks = 0;
        var button = new Button("Save").Click(() => clicks++);
        using var app = Show(new VStack(new Button("Before"), button, new Button("After")));
        var before = app.GetTree();
        button.Use(new ComposedButton());
        app.Turn();
        Assert.AreEqual(before, WithoutPlaces(before, app.GetTree()), "A screen reader finds the same.");
        Assert.AreEqual("Save", app.Find(Role.Button, "Save").Node.Name);

        // The inner button takes nothing.
        var inner = Find<Button>(button);
        Assert.IsTrue(inner.IsMadeByRenderer);
        var place = new RectF64(inner.GetPositionInWindow(), inner.Size).Center;
        Click(app, place);
        Assert.AreEqual(1, clicks);
        Assert.IsTrue(button.IsHovered);
        Assert.IsFalse(inner.IsHovered);
        Assert.IsFalse(inner.Focus());

        app.Find(Role.Button, "Before").Focus();
        app.PressKey(Key.Tab);
        Assert.AreSame(button, app.Window.FocusedVisual);
        app.PressKey(Key.Tab);
        Assert.AreEqual("After", ((TextBlock)((Button)app.Window.FocusedVisual!).Content!).Text);
    }

    [TestMethod]
    public void Contract_HoldsForAComposedButton() => ControlContract.Verify(static () => new Button("Save").Use(new ComposedButton()));

    [TestMethod]
    public void Visuals_ReadTheStatesOfTheControl()
    {
        var button = new Button("Save").Use(new ComposedButton());
        using var app = Show(button);
        var mark = Find<TextBlock>(button);
        Assert.AreEqual("out", mark.Text);
        app.Find(Role.Button).Hover();
        Assert.AreEqual("over", mark.Text);
        Assert.AreEqual(1, app.Inspector.Capture(new SnapshotOptions()).Nodes.Count(static node => node.Role == Role.Button));
    }

    [TestMethod]
    public void Build_RunsOnce()
    {
        var renderer = new ComposedButton();
        var button = new Button("Save").Use(renderer);
        var stack = new VStack(button);
        using var app = Show(stack);
        app.Application.Use(Theme.Aubade);
        app.Application.Use(Theme.Aubade with { Density = Density.Touch });
        app.Turn();
        button.IsEnabled = false;
        app.Turn();
        stack.Remove(button);
        app.Turn();
        stack.Add(button);
        app.Turn();
        Assert.AreEqual(1, renderer.Built);

        // Another renderer drops the visuals.
        button.Use(TimbreButton.Default);
        app.Turn();
        button.Use(renderer);
        app.Turn();
        Assert.AreEqual(2, renderer.Built);
    }

    [TestMethod]
    public void Content_CanChangeWhileItIsShown()
    {
        var (first, second) = (new TextBlock("One"), new TextBlock("Two"));
        var button = new Button(first).Use(new ComposedButton());
        using var app = Show(button);
        Assert.AreSame(first, button.Content);
        Assert.AreSame(app.Window, first.Window);

        button.Content = second;
        Assert.IsNull(first.Parent);
        Assert.AreSame(second, button.Content);
        app.Turn();
        Assert.IsNull(first.Window);
        Assert.AreSame(app.Window, second.Window);
        Assert.AreEqual("Two", app.Find(Role.Button).Node.Name);

        button.Content = null;
        app.Turn();
        Assert.IsNull(second.Window);
        button.Content = first;
        app.Turn();
        Assert.AreSame(app.Window, first.Window);

        // The content is free for others afterwards.
        button.Content = null;
        app.Window.Content = new VStack(first, second);
        app.Turn();
        Assert.AreSame(app.Window, second.Window);
    }

    [TestMethod]
    public void AnotherRenderer_BringsTheContentBack()
    {
        var log = new List<string>();
        var content = new Listener(log);
        var button = new Button(content);
        using var app = Show(button);
        var size = button.Size;
        button.Use(new ComposedButton());
        app.Turn();
        Assert.AreNotEqual(size, button.Size);
        Assert.IsInstanceOfType<ControlPart>(content.Parent);

        app.Window.Content!.Use(new Skin());
        button.Use(TimbreButton.Default);
        app.Turn();
        Assert.AreEqual(size, button.Size);
        Assert.AreSame(button, content.Parent);
        Assert.AreSame(app.Window, content.Window);
        CollectionAssert.AreEqual(new[] { "in", "out", "in", "out", "in" }, log);
    }

    [TestMethod]
    public void Focus_StaysInTheContent()
    {
        var box = new TextBox { Name = "Name" };
        var plate = new Plate(box);
        using var app = Show(new VStack(new Button("Before"), plate));
        box.Focus();
        app.Type("abc");
        plate.Use(new ComposedPlate());
        app.Turn();
        Assert.IsTrue(box.IsFocused);
        app.Type("d");
        Assert.AreEqual("abcd", box.Text);
        plate.Use(TimbrePlate.Default);
        app.Turn();
        Assert.IsTrue(box.IsFocused);
        app.Type("e");
        Assert.AreEqual("abcde", box.Text);

        // The pointer finds what the plate has itself.
        plate.Use(new ComposedPlate());
        app.Turn();
        app.Find(Role.Button, "Before").Focus();
        Click(app, new RectF64(box.GetPositionInWindow(), box.Size).Center);
        Assert.IsTrue(box.IsFocused);
    }

    [TestMethod]
    public void WhatNoPartShows_IsNotInTheWindow()
    {
        var content = new TextBlock("Hidden");
        var button = new Button(content).Use(new EmptyButton());
        using var app = Show(button);
        Assert.AreSame(content, button.Content);
        Assert.IsNull(content.Window);
        Assert.AreEqual(new SizeF64(11, 12), button.Size);
        button.Use(TimbreButton.Default);
        app.Turn();
        Assert.AreSame(app.Window, content.Window);
    }

    [TestMethod]
    public void Part_ShowsOnlyWhatTheControlHas()
    {
        var button = new Button("Go").Use(new WrongPart());
        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => Show(button));
        Assert.Contains("is not in Button", exception.Message);
    }

    [TestMethod]
    public void ScrollViewer_CannotBeMadeOfVisuals()
    {
        var viewer = new ScrollViewer(new TextBlock("Text")).Use(new ComposedViewer());
        Assert.ThrowsExactly<NotSupportedException>(() => Show(viewer));
    }

    [TestMethod]
    public void HotReload_KeepsTheFocus()
    {
        using var app = Show(static () => new VStack(new Button("One"), new Button("Two").Use(new ComposedButton())));
        app.Find(Role.Button, "Two").Focus();
        app.Run(() => Assert.IsTrue(Hosting.HotReload.Reload(app.Application)));
        Assert.AreEqual("Two", app.Find(Role.Button, "Two").Node.Name);
        Assert.IsTrue((app.Find(Role.Button, "Two").Node.States & SemanticStates.Focused) != 0);
    }

    [TestMethod]
    public void WhatARendererKeeps_IsDroppedWithIt()
    {
        var (keeps, other) = (new KeepingButton(), new KeepingButton());
        var button = new Button("Go").Use(keeps);
        var stack = new VStack(button);
        using var app = Show(stack);
        var first = keeps.Last!;
        app.Find(Role.Button).Hover();
        Assert.AreSame(first, keeps.Last);
        Assert.AreEqual(1, keeps.Created);

        button.Use(other);
        app.Turn();
        Assert.IsTrue(first.IsDisposed);
        Assert.AreEqual(1, other.Created);

        // A renderer that keeps nothing drops it too.
        button.Use(TimbreButton.Default);
        app.Turn();
        Assert.IsTrue(other.Last!.IsDisposed);

        button.Use(keeps);
        app.Turn();
        Assert.AreEqual(2, keeps.Created);
        stack.Remove(button);
        app.Turn();
        Assert.IsTrue(keeps.Last!.IsDisposed);
    }

    [TestMethod]
    public void Library_IsShownByItsOwnPartOfTheSkin()
    {
        var knob = new Knob();
        using var app = Show(knob);
        Assert.AreEqual(new SizeF64(20, 20), knob.Size);
        app.Application.Use(new DraftSkin());
        app.Turn();
        Assert.AreEqual(new SizeF64(20, 20), knob.Size, "This skin does not know the library.");
        app.Application.Use(new DraftSkin { Parts = [new OtherPart(), new LargeAudioSkin()] });
        app.Turn();
        Assert.AreEqual(new SizeF64(40, 40), knob.Size);
        Assert.ThrowsExactly<ArgumentNullException>(static () => new Skin { Parts = null! });
        Assert.ThrowsExactly<ArgumentNullException>(static () => new Skin { Parts = [null!] });
    }

    private static TestApplication Show(Visual content) => Show(() => content);

    private static TestApplication Show(Func<Visual> create) => new(() => new Window("Test") { Width = 400, Height = 300, Content = new VStack(create()) });

    private static void Click(TestApplication app, PointF64 place)
    {
        app.MovePointer(place);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left });
    }

    private static T Find<T>(Visual around)
        where T : Visual
    {
        foreach (var child in around.UntrackedChildren)
        {
            if (child is T found || (found = Find<T>(child)) is not null)
            {
                return found;
            }
        }

        return null!;
    }

    /// <summary>Only the sizes can differ.</summary>
    private static string WithoutPlaces(string before, string after)
        => before.Split('\n').Length == after.Split('\n').Length ? before : after;

    private sealed class ComposedPlate : ComposedRenderer<Plate>
    {
        protected override Visual Build(Plate plate) => new VStack(new TextBlock("Title"), Part(plate, () => plate.Content));
    }

    private sealed class EmptyButton : ComposedRenderer<Button>
    {
        protected override Visual Build(Button control) => new Probe(11, 12);
    }

    private sealed class WrongPart : ComposedRenderer<Button>
    {
        protected override Visual Build(Button control) => Part(control, static () => new TextBlock("Another"));
    }

    private sealed class ComposedViewer : ComposedRenderer<ScrollViewer>
    {
        protected override Visual Build(ScrollViewer control) => new Probe(1, 1);
    }

    private sealed class Listener(List<string> log) : Visual
    {
        protected override void OnAttached() => log.Add("in");

        protected override void OnDetached() => log.Add("out");
    }

    private sealed class KeepingButton : ControlRenderer<Button>
    {
        private readonly Func<Kept> _create;

        public KeepingButton() => _create = () =>
        {
            Created++;
            return new Kept();
        };

        public int Created { get; private set; }

        public Kept? Last { get; private set; }

        public override void Render(Button control, DrawContext context)
        {
            _ = control.IsHovered;
            Last = Keep(control, _create);
        }
    }

    private sealed class Kept : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }

    private class AudioSkin : SkinPart
    {
        public static AudioSkin Default { get; } = new();

        public virtual ControlRenderer<Knob> GetKnob(Knob knob) => KnobRenderer.Small;
    }

    private sealed class LargeAudioSkin : AudioSkin
    {
        public override ControlRenderer<Knob> GetKnob(Knob knob) => KnobRenderer.Large;
    }

    private sealed class OtherPart : SkinPart;

    private sealed class Knob : Control
    {
        protected override ControlRenderer GetRenderer(Skin skin) => skin.Part(AudioSkin.Default).GetKnob(this);
    }

    private sealed class KnobRenderer(double size) : ControlRenderer<Knob>
    {
        public static readonly KnobRenderer Small = new(20);
        public static readonly KnobRenderer Large = new(40);

        public override SizeHints Measure(Knob control, MeasureContext context) => new(new SizeF64(size, size));

        public override void Render(Knob control, DrawContext context) => context.Fill(context.Bounds, ThemeColor.Accent);
    }
}
