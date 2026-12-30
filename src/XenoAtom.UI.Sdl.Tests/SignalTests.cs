// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using SDL3;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>What asks a program to end from outside. No signal is sent here, because it would go to the program that runs the tests. The check <c>signal</c> sends one.</summary>
[TestClass]
public sealed class SignalTests
{
    [TestMethod]
    [Timeout(10_000)]
    public void Signal_ClosesTheWindowsOfAnAppAtRest()
    {
        SDL.SetHint(SDL.Hints.VideoDriver, "dummy");
        try
        {
            var platform = new SdlPlatform(new SoftwareSurfaces());
            var reasons = new List<CloseReason>();
            var wasCanceled = new List<bool>();
            Thread? sender = null;
            Application.Run(platform, () =>
            {
                var window = new Window("Signal") { Width = 100, Height = 100 };
                window.Closing += closing =>
                {
                    // The first one comes before there is a window. An app that does not want to close stays, and the next one asks again.
                    reasons.Add(closing.Reason);
                    closing.IsCanceled = reasons.Count == 1;
                    if (closing.IsCanceled)
                    {
                        Application.Current.Dispatcher.Post(Send);
                    }

                    return ValueTask.CompletedTask;
                };
                Send();
                return window;
            });
            sender!.Join();
            CollectionAssert.AreEqual(new[] { CloseReason.System, CloseReason.System }, reasons);
            CollectionAssert.AreEqual(new[] { true, true }, wasCanceled, "The program does not end by the signal, but because its windows have closed.");

            void Send()
            {
                // As the runtime does, on a thread of its own. SDL waits then for the next event.
                sender = new Thread(() =>
                {
                    var context = new PosixSignalContext(PosixSignal.SIGTERM);
                    platform.HandleSignal(context);
                    lock (wasCanceled)
                    {
                        wasCanceled.Add(context.Cancel);
                    }
                });
                sender.Start();
            }
        }
        finally
        {
            SDL.ResetHint(SDL.Hints.VideoDriver);
        }
    }

    [TestMethod]
    public void SignalWhileTheAppHangs_EndsTheProgram()
    {
        // The thread of the windows works, and has told that the other one does not answer.
        var platform = new SdlPlatform(new SoftwareSurfaces()) { IsResponding = false };
        var hanging = new PosixSignalContext(PosixSignal.SIGTERM);
        platform.HandleSignal(hanging);
        Assert.IsFalse(hanging.Cancel, "Nobody would close the windows.");
        platform.IsResponding = true;
        var working = new PosixSignalContext(PosixSignal.SIGTERM);
        platform.HandleSignal(working);
        Assert.IsTrue(working.Cancel);
    }

    [TestMethod]
    public void SecondSignalWhileTheThreadOfTheWindowsHangs_EndsTheProgram()
    {
        // Nobody takes the first one.
        var platform = new SdlPlatform(new SoftwareSurfaces());
        var (first, second) = (new PosixSignalContext(PosixSignal.SIGINT), new PosixSignalContext(PosixSignal.SIGINT));
        platform.HandleSignal(first);
        platform.HandleSignal(second);
        Assert.IsTrue(first.Cancel);
        Assert.IsFalse(second.Cancel, "The system ends the program.");
    }
}
