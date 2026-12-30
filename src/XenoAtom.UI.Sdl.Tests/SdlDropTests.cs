// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Controls;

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
            platform.Platform.DragLater(turn =>
            {
                // Nothing here comes back to the loop of SDL.
                var before = platform.FrameCount;
                Push(platform, SDL_EventType.SDL_EVENT_DROP_BEGIN);
                Push(platform, SDL_EventType.SDL_EVENT_DROP_POSITION, 50, 60);
                while (_said.Count == 0 || platform.FrameCount == before)
                {
                    Assert.IsTrue(turn());
                    Thread.Sleep(1);
                }

                (heard, frames) = (_said.Count, platform.FrameCount - before);
                Push(platform, SDL_EventType.SDL_EVENT_DROP_FILE, 50, 60, s_file);
                Push(platform, SDL_EventType.SDL_EVENT_DROP_COMPLETE, 50, 60);
                while (!_said[^1].StartsWith("drop", StringComparison.Ordinal))
                {
                    Assert.IsTrue(turn());
                    Thread.Sleep(1);
                }

                (dropped, isDone) = (true, true);
            });
            platform.Wake();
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

    private Window Create() => new("Test")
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
