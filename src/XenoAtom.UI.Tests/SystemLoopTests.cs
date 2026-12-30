// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Tests;

/// <summary>The system runs a loop of its own in the middle of <see cref="IWindowPlatform.Wait"/>, and the platform gives the windows their turns with <see cref="IPlatformSink.Turn"/>.</summary>
[TestClass]
public sealed class SystemLoopTests
{
    [TestMethod]
    public void Turn_ShowsAChange_AndThenRests()
    {
        var text = new State<string>("one");
        var platform = new ScriptedPlatform();
        using var run = new ScriptedRun(platform, new Window("Test") { Width = 200, Height = 80, Content = new TextBlock(() => text.Value) }, new ManualTime());
        run.Turn();
        var frames = run.Window.Frames.Count;
        Assert.IsFalse(platform.Sink.Turn());
        Assert.HasCount(frames, run.Window.Frames);

        text.Value = "two";
        while (platform.Sink.Turn())
        {
        }

        Assert.HasCount(frames + 1, run.Window.Frames);
    }

    [TestMethod]
    public void Turn_RunsWhatTheAppHasPosted()
    {
        var platform = new ScriptedPlatform();
        var window = new Window("Test") { Width = 200, Height = 80 };
        using var run = new ScriptedRun(platform, window, new ManualTime());
        run.Turn();
        window.Dispatcher.Post(() => window.Close());
        while (platform.Sink.Turn())
        {
        }

        Assert.IsFalse(run.Runner.IsRunning);
    }
}
