// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using static XenoAtom.UI.Sdl.WindowsFrame;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>What the messages of Windows mean for the button that makes a window large. Nothing here runs on Windows.</summary>
[TestClass]
public sealed class WindowsFrameTests
{
    /// <summary>The sizes on Windows with 64 bits, by the headers of Microsoft: MARGINS, RECT, MONITORINFO, APPBARDATA and TRACKMOUSEEVENT.</summary>
    [TestMethod]
    public unsafe void Structs_HaveTheSizesOfWindows()
    {
        Assert.AreEqual(16, sizeof(Margins));
        Assert.AreEqual(16, sizeof(Rect));
        Assert.AreEqual(40, sizeof(DisplayInfo));
        Assert.AreEqual(48, sizeof(BarRequest));
        Assert.AreEqual(24, sizeof(TrackRequest));
        var bar = default(BarRequest);
        Assert.AreEqual(24, (int)((byte*)&bar.Bounds - (byte*)&bar));
        Assert.AreEqual(40, (int)((byte*)&bar.Value - (byte*)&bar));
    }

    [TestMethod]
    public void Click_IsOneOfTheApplication()
        => Verify(
            (NcMouseMove, MaximizeButton, Steps.Move | Steps.Track),
            (NcMouseMove, MaximizeButton, Steps.Move),
            (NcLeftDown, MaximizeButton, Steps.Press | Steps.Take),
            (NcLeftUp, MaximizeButton, Steps.Release | Steps.Take),

            // Two fast clicks. Windows would draw an old button for the second one.
            (NcLeftDoubleClick, MaximizeButton, Steps.Press | Steps.Take),
            (NcLeftUp, MaximizeButton, Steps.Release | Steps.Take));

    [TestMethod]
    public void PointerThatLeaves_IsAskedForAgain()
        => Verify(
            (NcMouseMove, MaximizeButton, Steps.Move | Steps.Track),
            (NcMouseLeave, 0, Steps.Leave),
            (NcMouseLeave, 0, Steps.None),
            (NcMouseMove, MaximizeButton, Steps.Move | Steps.Track),
            (NcMouseMove, Caption, Steps.Leave),
            (NcMouseMove, Caption, Steps.None),
            (NcMouseMove, MaximizeButton, Steps.Move | Steps.Track));

    [TestMethod]
    [DataRow(NcMouseLeave, 0)]
    [DataRow(NcMouseMove, 2)]
    public void PressThatIsDraggedAway_IsNoClick(uint message, int part)
        => Verify(
            (NcMouseMove, MaximizeButton, Steps.Move | Steps.Track),
            (NcLeftDown, MaximizeButton, Steps.Press | Steps.Take),
            (message, part, Steps.ReleaseOutside | Steps.Leave),

            // The button of the mouse was released in the content, and comes back later.
            (NcMouseMove, MaximizeButton, Steps.Move | Steps.Track),
            (NcLeftUp, MaximizeButton, Steps.Take));

    [TestMethod]
    public void PressWithoutAMove_IsAlsoTracked()
        => Verify(
            (NcLeftDown, MaximizeButton, Steps.Press | Steps.Take | Steps.Track),
            (NcMouseLeave, 0, Steps.ReleaseOutside | Steps.Leave));

    [TestMethod]
    public void PointerBetweenTheButtonAndTheContent_IsNotLost()
        => Verify(
            (NcMouseMove, MaximizeButton, Steps.Move | Steps.Track),
            (MouseLeave, 0, Steps.MoveAgain),
            (MouseMove, 0, Steps.None),
            (NcMouseLeave, 0, Steps.None),
            (MouseLeave, 0, Steps.None),
            (NcLeftDown, MaximizeButton, Steps.Press | Steps.Take | Steps.Track),

            // With the control key, the flags of the keys are the same number as the button.
            (MouseMove, MaximizeButton, Steps.ReleaseOutside));

    [TestMethod]
    public void OtherParts_BelongToWindows()
        => Verify((NcMouseMove, Caption, Steps.None), (NcLeftUp, Caption, Steps.None), (NcLeftDown, 12, Steps.None), (NcLeftDoubleClick, 12, Steps.None));

    [TestMethod]
    public void PressOnTheTitle_IsTold_AndStaysWithWindows()
        => Verify((NcLeftDown, Caption, Steps.PressTitle), (NcLeftDoubleClick, Caption, Steps.PressTitle));

    [TestMethod]
    [Timeout(30_000)]
    public void Button_IsOnlyWhereTheWindowCanBecomeLarge()
    {
        using var test = new SdlFrameTests.Setup();
        var request = new WindowRequest("Test", new SizeF64(100, 100)) { Frame = WindowFrameKind.Content };
        var window = Open(request);
        Assert.IsTrue(window.IsOnMaximizeButton(new PointF64(70, 15)));
        Assert.IsFalse(window.IsOnMaximizeButton(new PointF64(50, 15)), "The title.");
        Assert.IsFalse(window.IsOnMaximizeButton(new PointF64(70, 2)), "The user resizes the window at its edge.");
        Push(SDL_EventType.SDL_EVENT_WINDOW_MAXIMIZED);
        Assert.IsTrue(window.IsOnMaximizeButton(new PointF64(70, 2)), "It has no edge now.");
        Push(SDL_EventType.SDL_EVENT_WINDOW_ENTER_FULLSCREEN);
        Assert.IsFalse(window.IsOnMaximizeButton(new PointF64(70, 15)));
        Assert.IsFalse(Open(request with { SizeToContent = true }).IsOnMaximizeButton(new PointF64(70, 15)));

        SdlWindow Open(WindowRequest wanted)
        {
            var opened = (SdlWindow)test.Platform.Create(wanted, test);
            opened.Present(new WindowFrame
            {
                Picture = new PictureRecorder(),
                Metrics = opened.Metrics!.Value,
                Parts = [new WindowPartArea(RectF64.FromSize(0, 0, 100, 30), WindowPart.Title), new WindowPartArea(RectF64.FromSize(60, 0, 40, 30), WindowPart.Maximize)],
            });
            return opened;
        }

        void Push(SDL_EventType type)
        {
            var e = default(SDL_Event);
            (e.window.type, e.window.windowID) = (type, window.Id);
            PlayedPlatform.Push(e);
            test.Platform.Wait(false);
        }
    }

    [TestMethod]
    [Timeout(30_000)]
    public void Events_ComeToTheButtonOfTheApplication()
    {
        var clicks = 0;
        var button = new Button("Large") { Width = 80, Height = 40 }.Click(() => Interlocked.Increment(ref clicks));
        PlayedPlatform.Run(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack(button) }, Play);
        Assert.AreEqual(1, clicks);

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            var id = SDL_GetWindowID(platform.Window);
            var (x, y) = (30, 20);
            Push(id, Steps.Move, false, x, y);
            Push(id, Steps.Press, true, x, y);

            // The pointer goes away with the button of the mouse held. Nothing is pressed any more, so this release is no click.
            Push(id, Steps.ReleaseOutside | Steps.Leave, false, x, y);
            Push(id, Steps.Move, false, x, y);
            Push(id, Steps.Release, false, x, y);
            Push(id, Steps.Press, true, x, y);
            Push(id, Steps.Release, false, x, y);
            yield return () =>
            {
                platform.Wake();
                return Volatile.Read(ref clicks) == 1;
            };
        }
    }

    private static void Verify(params (uint Message, nint Part, Steps Steps)[] messages)
    {
        var state = default(State);
        for (var i = 0; i < messages.Length; i++)
        {
            (state, var steps) = Handle(state, messages[i].Message, messages[i].Part);
            Assert.AreEqual(messages[i].Steps, steps, $"Message {i}");
        }
    }
}
