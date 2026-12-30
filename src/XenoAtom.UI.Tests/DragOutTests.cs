// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the user drags out of all windows of the application goes on as a drag of the system, to another application.</summary>
[TestClass]
public sealed class DragOutTests
{
    private static readonly PointF64 s_inside = new(60, 40);
    private static readonly PointF64 s_outside = new(-200, 40);

    private readonly List<string> _said = [];

    [TestMethod]
    [DataRow(DropEffect.Copy, "ended Copy")]
    [DataRow(DropEffect.Move, "ended Move")]
    [DataRow(DropEffect.None, "ended None")]
    public void FilesAndAText_GoOut_AndTheSourceHearsWhatTheOtherAppHasDone(DropEffect effect, string expected)
    {
        using var app = Show(new DragData(new FileList(["/tmp/a.txt", "/tmp/b.txt"]), "two files") { Ended = effect => _said.Add($"ended {effect}") });
        Press(app, s_inside);
        Move(app, new PointF64(100, 40));
        Assert.IsNull(app.System.Drag.Out, "In the window the drag is of the app.");
        Move(app, s_outside);
        var content = app.System.Drag.Out;
        Assert.IsNotNull(content);
        Assert.AreEqual("a.txt b.txt", string.Join(' ', content.Files!.Select(static file => file.Name)));
        Assert.AreEqual("two files", content.Text);
        Assert.AreEqual(DropEffect.Copy | DropEffect.Move, content.Allowed);
        Assert.IsNull(FindOverlay(app), "The system shows its own picture.");
        AssertSaid();

        app.System.Drag.EndOut(effect);
        AssertSaid(expected);
        Assert.IsNull(app.System.Drag.Out);
    }

    [TestMethod]
    public void WhatTheSourceDoesNotAllow_IsNothing()
    {
        using var app = Show(new DragData("text") { Allowed = DropEffect.Copy, Ended = effect => _said.Add($"ended {effect}") });
        Drag(app, s_outside);
        app.System.Drag.EndOut(DropEffect.Move);
        AssertSaid("ended None");
    }

    [TestMethod]
    public void GrantsWithoutAPath_StayInTheApp()
    {
        var grant = new NamedGrant("a.txt");
        using var app = Show(new DragData(new FileList([grant])) { Ended = effect => _said.Add($"ended {effect}") });
        Drag(app, s_outside);
        Assert.IsNull(app.System.Drag.Out);
        Release(app, s_outside);
        AssertSaid("ended None");
    }

    [TestMethod]
    public void WithoutADragOfTheSystem_TheDragStaysInTheApp()
    {
        using var app = Show(new DragData("text") { Ended = effect => _said.Add($"ended {effect}") }, TestPlatform.AllFeatures & ~PlatformFeatures.DragOut);
        Drag(app, s_outside);
        Assert.IsNull(app.System.Drag.Out);
        Move(app, s_inside);
        Assert.IsNotNull(FindOverlay(app), "It is still a drag of the app.");
        Release(app, s_inside);
        AssertSaid("ended None");
    }

    [TestMethod]
    public void BackOverTheWindow_ItIsWhatTheAppDrags_AndTheSourceHearsOnce()
    {
        var item = new object();
        using var app = Show(new DragData(item, "text") { Ended = effect => _said.Add($"ended {effect}") });
        Drag(app, s_outside);
        var target = app.Find(Role.Button, "Target").Bounds.Center;
        Move(app, target);
        Assert.IsTrue(FindOverlay(app) is { HasPicture: false }, "The system shows its own picture, and the app only the mark.");
        Release(app, target);
        AssertSaid("drop item Move inside", "ended Move");
        Assert.IsNull(app.System.Drag.Out);
    }

    [TestMethod]
    public void ThePointerThatGoesOutAgain_KeepsTheDragOfTheSystem()
    {
        using var app = Show(new DragData(new object(), "text") { Ended = effect => _said.Add($"ended {effect}") });
        Drag(app, s_outside);
        Move(app, app.Find(Role.Button, "Target").Bounds.Center);
        Move(app, s_outside);
        Release(app, s_outside);
        AssertSaid();
        app.System.Drag.EndOut(DropEffect.Copy);
        AssertSaid("ended Copy");
    }

    [TestMethod]
    public void AWindowThatCloses_EndsItsDragOut()
    {
        using var app = Show(new DragData("text") { Ended = effect => _said.Add($"ended {effect}") });
        Drag(app, s_outside);
        app.Run(() => app.Window.Close());
        AssertSaid("ended None");
    }

    private TestApplication Show(DragData data, PlatformFeatures features = TestPlatform.AllFeatures)
    {
        var source = new Plate(new TextBlock("Source")) { Width = 120, Height = 80 }.Drag(() => data);
        var target = new Button("Target")
            .Drop((DropEvent e, object item) => _said.Add($"drop item {e.Effect}{(e.IsFromOutside ? " outside" : " inside")}"))
            .Drop((DropEvent e, string text) => _said.Add($"drop {text} {e.Effect}{(e.IsFromOutside ? " outside" : " inside")}"));
        return new(() => new Window("Test") { Width = 400, Height = 300, Content = new HStack(source, target) { Spacing = 20 } }, new TestOptions { Features = features });
    }

    private void AssertSaid(params string[] expected) => Assert.AreEqual(string.Join("\n", expected), string.Join("\n", _said));

    private static void Drag(TestApplication app, PointF64 to)
    {
        Press(app, s_inside);
        Move(app, new PointF64(100, 40));
        Move(app, to);
    }

    private static void Press(TestApplication app, PointF64 place)
    {
        Send(app, new InputEvent { Kind = InputEventKind.PointerMoved, Position = place });
        Send(app, new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
    }

    private static void Move(TestApplication app, PointF64 place)
        => Send(app, new InputEvent { Kind = InputEventKind.PointerMoved, Position = place, HeldButtons = PointerButtons.Left });

    private static void Release(TestApplication app, PointF64 place)
        => Send(app, new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left });

    private static void Send(TestApplication app, in InputEvent input) => app.Send(app.Inspector.GetNode(app.Window), input);

    /// <summary>A file of a system that gives only a name, as Melody does.</summary>
    private sealed class NamedGrant(string name) : FileGrant(name, path: null);

    private static DragOverlay? FindOverlay(TestApplication app) => app.Window.Layers.Select(static layer => layer.Content).OfType<DragOverlay>().SingleOrDefault();
}
