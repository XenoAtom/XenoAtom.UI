// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.Drawing;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>What SDL tells of something from another application.</summary>
[TestClass]
public sealed class SdlDropTests
{
    private const int Timeout = 8_000;

    // SDL keeps only the pointer of a text.
    private static readonly nint s_file = Marshal.StringToCoTaskMemUTF8("/tmp/été 1.txt");
    private static readonly nint s_other = Marshal.StringToCoTaskMemUTF8("/tmp/b.txt");
    private static readonly nint s_line = Marshal.StringToCoTaskMemUTF8("First line");
    private static readonly nint s_nextLine = Marshal.StringToCoTaskMemUTF8("Second line");

    private readonly List<string> _said = [];
    private Window? _window;

    [TestMethod]
    [Timeout(Timeout, CooperativeCancellation = false)]
    public void Files_ComeAtTheEnd_AllTogether()
    {
        PlayedPlatform.Run(Create, Play);

        // The place that SDL tells twice comes once. Before the drop, the target hears what it is.
        Assert.HasCount(3, _said);
        Assert.AreEqual("over unknown at 50,60", _said[0]);
        StringAssert.EndsWith(_said[1], "at 70,60");
        Assert.AreEqual("drop été 1.txt, b.txt at 70,60 Copy", _said[2]);

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            Push(platform, SDL_EventType.SDL_EVENT_DROP_BEGIN);
            Push(platform, SDL_EventType.SDL_EVENT_DROP_POSITION, 50, 60);
            Push(platform, SDL_EventType.SDL_EVENT_DROP_POSITION, 50, 60);
            yield return () => _said.Count > 0;
            Push(platform, SDL_EventType.SDL_EVENT_DROP_FILE, 50, 60, s_file);
            Push(platform, SDL_EventType.SDL_EVENT_DROP_FILE, 50, 60, s_other);
            Push(platform, SDL_EventType.SDL_EVENT_DROP_COMPLETE, 70, 60);
            yield return () => _said[^1].StartsWith("drop", StringComparison.Ordinal);
        }
    }

    [TestMethod]
    [Timeout(Timeout, CooperativeCancellation = false)]
    public void FilesThatTheSystemOpens_AreOneRequest()
    {
        var requests = new List<Hosting.ActivationRequest>();
        PlayedPlatform.Run(Create, Play);
        Assert.HasCount(1, requests);
        CollectionAssert.AreEqual(new[] { "/tmp/été 1.txt", "/tmp/b.txt" }, requests[0].Arguments.ToArray());

        Window Create()
        {
            Application.Current.Opened += requests.Add;
            return new Window("Test");
        }

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            yield return () => platform.FrameCount > 0;

            // As macOS tells it: each file for itself, and without a window. Without a screen, SDL drops what no window wants.
            SdlDrops.SetEnabled(true);
            foreach (var file in new[] { s_file, s_other })
            {
                PushWithoutWindow(SDL_EventType.SDL_EVENT_DROP_FILE, file);
                PushWithoutWindow(SDL_EventType.SDL_EVENT_DROP_COMPLETE, 0);
            }

            yield return () => requests.Count > 0;
        }
    }

    [TestMethod]
    [Timeout(Timeout, CooperativeCancellation = false)]
    public void LinesOfAText_AreOneText()
    {
        PlayedPlatform.Run(Create, Play);
        Assert.AreEqual("text First line/Second line", _said[^1]);

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            Push(platform, SDL_EventType.SDL_EVENT_DROP_BEGIN);
            Push(platform, SDL_EventType.SDL_EVENT_DROP_POSITION, 50, 60);
            Push(platform, SDL_EventType.SDL_EVENT_DROP_TEXT, 50, 60, s_line);
            Push(platform, SDL_EventType.SDL_EVENT_DROP_TEXT, 50, 60, s_nextLine);
            Push(platform, SDL_EventType.SDL_EVENT_DROP_COMPLETE, 50, 60);
            yield return () => _said.Count > 0 && _said[^1].StartsWith("text", StringComparison.Ordinal);
        }
    }

    [TestMethod]
    [Timeout(Timeout, CooperativeCancellation = false)]
    public void AnEndWithoutAnything_IsNoDrop()
    {
        PlayedPlatform.Run(Create, Play);
        Assert.IsFalse(_said.Exists(static text => !text.StartsWith("over", StringComparison.Ordinal)));

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            Push(platform, SDL_EventType.SDL_EVENT_DROP_BEGIN);
            Push(platform, SDL_EventType.SDL_EVENT_DROP_POSITION, 50, 60);
            yield return () => _said.Count > 0;
            Push(platform, SDL_EventType.SDL_EVENT_DROP_COMPLETE);
            yield return () => true;
        }
    }

    /// <summary>On Windows a drag has a loop of its own until the drop, and the windows go on in it.</summary>
    [TestMethod]
    [Timeout(Timeout, CooperativeCancellation = false)]
    public void WhileTheSystemDrags_ATargetHears_AndDraws()
    {
        var (heard, frames, dropped) = (0, 0, false);
        PlayedPlatform.Run(Create, Play);
        Assert.AreEqual(1, heard);
        Assert.IsGreaterThan(0, frames);
        Assert.IsTrue(dropped);

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            yield return () => platform.FrameCount > 0;
            var isDone = false;
            platform.Platform.DragLater(drag =>
            {
                // Nothing here comes back to the loop of SDL.
                var before = platform.FrameCount;
                Push(platform, SDL_EventType.SDL_EVENT_DROP_BEGIN);
                Push(platform, SDL_EventType.SDL_EVENT_DROP_POSITION, 50, 60);
                while (_said.Count == 0 || platform.FrameCount == before)
                {
                    drag.Turn();
                    Assert.IsTrue(drag.CanGoOn);
                    Thread.Sleep(1);
                }

                (heard, frames) = (_said.Count, platform.FrameCount - before);
                Push(platform, SDL_EventType.SDL_EVENT_DROP_FILE, 50, 60, s_file);
                Push(platform, SDL_EventType.SDL_EVENT_DROP_COMPLETE, 50, 60);
                while (!_said[^1].StartsWith("drop", StringComparison.Ordinal))
                {
                    drag.Turn();
                    Assert.IsTrue(drag.CanGoOn);
                    Thread.Sleep(1);
                }

                (dropped, isDone) = (true, true);
            });
            platform.Wake();
            yield return () => isDone;
        }
    }

    /// <summary>
    /// SDL says of the end of a drag that allows no copy only that it has left. It is a drop where the button went up, and nowhere else. SDL also hears of no key, but the system says which are down.
    /// </summary>
    [TestMethod]
    [DataRow(true, true)]
    [DataRow(true, false)]
    [DataRow(false, false)]
    [Timeout(Timeout, CooperativeCancellation = false)]
    public void TheDragOfTheApp_IsDroppedWhereItIsReleased(bool isOverTheWindow, bool isCopy)
    {
        Window? window = null;
        var plate = new Plate(new TextBlock("Source")).Drag(() => new DragData("own") { Ended = effect => _said.Add($"ended {effect}") })
            .Drop((DropEvent e, string? _) => _said.Add($"over {e.Effect}"), (DropEvent e, string text) => _said.Add($"drop {text} {e.Effect}"));
        PlayedPlatform.Run(() => window = new Window("Test") { Width = 200, Height = 200, Content = plate }, Play);
        Assert.AreEqual(!isOverTheWindow ? "over Move|ended None" : isCopy ? "over Move|over Copy|drop own Copy|ended Copy" : "over Move|drop own Move|ended Move", string.Join('|', _said.Distinct()));

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            yield return () => platform.FrameCount > 0;

            // The system has taken the drag of the application.
            var isOut = false;
            window!.Dispatcher.Post(() =>
            {
                var drags = window.Application!.Drags!;
                Assert.IsTrue(drags.TryStart(window, plate, new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(50, 50), HeldButtons = PointerButtons.Left, TargetWindow = -1 }));
                drags.DraggedOut(window);
                Volatile.Write(ref isOut, true);
            });
            yield return () => Volatile.Read(ref isOut);
            var isDone = false;
            platform.Platform.DragLater(drag =>
            {
                drag.SetModifiers(KeyModifiers.None);
                Push(platform, SDL_EventType.SDL_EVENT_DROP_BEGIN);
                Push(platform, SDL_EventType.SDL_EVENT_DROP_POSITION, 50, 60);
                drag.Turn();
                if (isCopy)
                {
                    drag.SetModifiers(OperatingSystem.IsMacOS() ? KeyModifiers.Alt : KeyModifiers.Control);
                    Push(platform, SDL_EventType.SDL_EVENT_DROP_POSITION, 50, 60);
                    drag.Turn();
                }

                drag.Release(isOverTheWindow ? platform.Platform.FindWindow(SDL_GetWindowID(platform.Window)) : null);
                Push(platform, SDL_EventType.SDL_EVENT_DROP_COMPLETE, 50, 60);
                drag.Turn();
                isDone = true;
            });
            yield return () => isDone && _said.Count > 0 && (!isOverTheWindow || _said[^1].StartsWith("ended", StringComparison.Ordinal));
        }
    }

    /// <summary>The system can still call the target of a window that closes during the drag.</summary>
    [TestMethod]
    [Timeout(Timeout, CooperativeCancellation = false)]
    public void AWindowThatClosesDuringTheDrag_IsDestroyedAfterIt()
    {
        var (during, after) = (0, 0);
        Window? other = null;
        PlayedPlatform.Run(Create, Play);
        Assert.AreEqual(2, during);
        Assert.AreEqual(1, after);

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            yield return () => platform.Windows.Length == 1;
            var first = SDL_GetWindowID(platform.Window);
            _window!.Dispatcher.Post(() => _window.Application!.Show(other = new Window("Other") { Width = 100, Height = 100, Content = new TextBlock("Other") }));
            yield return () => platform.Windows.Length == 2;
            var second = Array.Find(Array.ConvertAll(platform.Windows, SDL_GetWindowID), id => id != first);
            var isDone = false;
            platform.Platform.DragLater(drag =>
            {
                other!.Dispatcher.Post(other.Close);
                while (platform.Platform.FindWindow(second) is not null)
                {
                    drag.Turn();
                    Thread.Sleep(1);
                }

                Assert.IsTrue(drag.CanGoOn);
                (during, isDone) = (SDL_GetWindows()!.Length, true);
            });
            yield return () => isDone;
            after = SDL_GetWindows()!.Length;
        }
    }

    /// <summary>macOS tells the end of a drag while the drop on a window of the application still waits in the queue of SDL.</summary>
    [TestMethod]
    [Timeout(Timeout, CooperativeCancellation = false)]
    public void TheEndOfADrag_ComesAfterTheDrop()
    {
        var isEmpty = false;
        PlayedPlatform.Run(Create, Play);
        Assert.IsTrue(isEmpty);

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            var isDone = false;
            platform.Platform.AfterDrops(() => (isEmpty, isDone) = (!SDL_HasEvents(SDL_EventType.SDL_EVENT_DROP_FILE, SDL_EventType.SDL_EVENT_DROP_POSITION), true));
            Push(platform, SDL_EventType.SDL_EVENT_DROP_BEGIN);
            Push(platform, SDL_EventType.SDL_EVENT_DROP_POSITION, 50, 60);
            Push(platform, SDL_EventType.SDL_EVENT_DROP_FILE, 50, 60, s_file);
            Push(platform, SDL_EventType.SDL_EVENT_DROP_COMPLETE, 50, 60);
            yield return () => isDone;
        }
    }

    [TestMethod]
    [Timeout(Timeout, CooperativeCancellation = false)]
    public void OnlyAWindowWithATarget_IsOffered()
    {
        var before = false;
        var after = false;
        VStack? stack = null;
        PlayedPlatform.Run(() => new Window("Test") { Width = 200, Height = 200, Content = stack = new VStack(new TextBlock("Text")) }, Play);
        Assert.IsFalse(before);
        Assert.IsTrue(after);

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            before = SDL_EventEnabled(SDL_EventType.SDL_EVENT_DROP_FILE);
            stack!.Dispatcher.Post(() => stack.Add(new TextBlock("Target").Drop((DropEvent _, FileList _) => { })));
            yield return () => SDL_EventEnabled(SDL_EventType.SDL_EVENT_DROP_FILE);
            after = true;
        }
    }

    private Window Create() => _window = new Window("Test")
    {
        Width = 200,
        Height = 200,
        Content = new ZStack { Width = 200, Height = 200 }
            .Drop((DropEvent e, FileList? files) => _said.Add($"over {files?.ToString() ?? "unknown"} at {e.Position.X:F0},{e.Position.Y:F0}"), (DropEvent e, FileList files) => _said.Add($"drop {string.Join(", ", files.Select(static file => file.Name))} at {e.Position.X:F0},{e.Position.Y:F0} {e.Effect}"))
            .Drop((DropEvent _, string text) => _said.Add($"text {text.Replace('\n', '/')}")),
    };

    private static unsafe void Push(PlayedPlatform platform, SDL_EventType type, float x = 0, float y = 0, nint data = 0)
    {
        var e = default(SDL_Event);
        (e.drop.type, e.drop.windowID, e.drop.x, e.drop.y) = (type, SDL_GetWindowID(platform.Window), x, y);
        e.drop.data = (byte*)data;
        PlayedPlatform.Push(e);
    }

    private static unsafe void PushWithoutWindow(SDL_EventType type, nint data)
    {
        var e = default(SDL_Event);
        e.drop.type = type;
        e.drop.data = (byte*)data;
        PlayedPlatform.Push(e);
    }
}
