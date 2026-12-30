// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a user does all the time allocates nothing: from the event to the frame.</summary>
[TestClass]
public sealed class AllocationTests
{
    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    [DataRow(false)]
    [DataRow(true)]
    public void Hover_AllocatesNothing(bool isDraft)
    {
        using var app = new TestApplication(CounterTests.CreateCounter);
        app.Application.Use(isDraft ? new DraftSkin() : new Skin());
        app.Turn();
        var (first, second) = (app.Find(Role.Button, "Click").Bounds.Center, app.Find(Role.Button, "Quiet").Bounds.Center);
        var (frames, runs) = (app.FrameCount, 0);
        var allocated = app.Allocations(() =>
        {
            runs++;
            app.MovePointer(first);
            app.MovePointer(second);
            app.LeavePointer();
        });
        Assert.AreEqual(0, allocated);
        Assert.AreEqual(runs * 3, app.FrameCount - frames, "Each move changes the picture.");
    }

    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    public void PressAndFocus_AllocateNothing()
    {
        using var app = new TestApplication(CounterTests.CreateCounter);
        var center = app.Find(Role.Button, "Normal").Bounds.Center;
        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Left });
            app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = center, Button = PointerButton.Left });
            app.PressKey(Key.Tab);
            app.PressKey(Key.Tab, KeyModifiers.Shift);
        }));
    }

    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    public void Layout_AllocatesNothing()
    {
        var probe = new Probe(10, 10);
        using var app = new TestApplication(() => new Window("Test") { Content = new Plate(new VStack(probe, new HStack(new Button("Go"), "text"))) });
        var height = 10;
        Assert.AreEqual(0, app.Allocations(() =>
        {
            probe.Wanted = new SizeF64(10, ++height);
            app.Turn();
        }));
    }

    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    public void TextThatStaysTheSame_AllocatesNothing()
    {
        var value = new State<double>(1);
        using var app = new TestApplication(() => new Window("Test") { Content = new TextBlock(() => $"{value.Value:F1} MiB of {128} {"files"}") });
        Assert.AreEqual(0, app.Allocations(() =>
        {
            value.Value += .001;
            app.Turn();
        }));
    }
}
