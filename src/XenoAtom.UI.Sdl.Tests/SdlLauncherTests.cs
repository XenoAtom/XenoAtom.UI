// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl.Tests;

[TestClass]
public sealed class SdlLauncherTests
{
    [TestMethod]
    public void SdlOpensALink_OnTheWindowThread()
    {
        var (wakes, thread) = (0, 0);
        var requests = new WindowThreadRequests(() => Interlocked.Increment(ref wakes));
        var links = new List<string>();
        var launcher = new SdlLauncher(requests)
        {
            OpenUrl = link =>
            {
                thread = Environment.CurrentManagedThreadId;
                links.Add(link);
                return link != "nobody:";
            },
        };
        var opened = Task.Run(() => launcher.OpenWithSdlAsync("https://example.com/", default).AsTask());
        var refused = launcher.OpenWithSdlAsync("nobody:", default).AsTask();
        SpinWait.SpinUntil(() => Volatile.Read(ref wakes) == 2, TimeSpan.FromSeconds(10));
        Assert.IsEmpty(links, "The window thread has not had a turn.");
        requests.Run();
        Assert.IsTrue(opened.Wait(TimeSpan.FromSeconds(10)) && opened.Result);
        Assert.IsTrue(refused.Wait(TimeSpan.FromSeconds(10)) && !refused.Result);
        Assert.AreEqual(Environment.CurrentManagedThreadId, thread);
        Assert.HasCount(2, links);
    }

    /// <summary>A token can live longer than the application.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AfterItsEnd_TheQueueKeepsNothing(bool isBefore)
    {
        using var cancellation = new CancellationTokenSource();
        var reference = Ask(cancellation.Token, isBefore);
        for (var i = 0; i < 10 && reference.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.IsFalse(reference.IsAlive);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference Ask(CancellationToken cancellationToken, bool isBefore)
    {
        var requests = new WindowThreadRequests(static () => { });
        var kept = new object();
        if (!isBefore)
        {
            requests.Close();
        }

        var task = requests.Ask(kept.GetHashCode, cancellationToken);
        requests.Close();
        Assert.IsTrue(task.IsCanceled);
        return new WeakReference(kept);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Linux_ShowsAFileInItsFolder(bool hasProgramForFiles)
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("The path is one of Linux.");
        }

        var commands = new List<string[]>();
        var launcher = new SdlLauncher(new WindowThreadRequests(static () => { }))
        {
            RunProgram = command =>
            {
                commands.Add(command);
                return command[0] != "dbus-send" || hasProgramForFiles;
            },
        };
        Assert.IsTrue(launcher.ShowOnLinux(new FileGrant("/tmp/a, #1 100%.txt")));
        Assert.HasCount(hasProgramForFiles ? 1 : 2, commands);

        // dbus-send would take a comma as the end of the link.
        Assert.AreEqual("array:string:file:///tmp/a%2C%20%231%20100%25.txt", commands[0][^2]);
        if (!hasProgramForFiles)
        {
            CollectionAssert.AreEqual(new[] { "xdg-open", "file:///tmp" }, commands[1]);
        }
    }

    [TestMethod]
    public void AFileThatHasGone_IsShownNowhere()
    {
        var launcher = new SdlLauncher(new WindowThreadRequests(static () => { })) { RunProgram = static _ => throw new InvalidOperationException() };
        Assert.IsFalse(launcher.ShowInFolderAsync(new FileGrant(Path.Combine(Path.GetTempPath(), "xaui-nothing"))).AsTask().GetAwaiter().GetResult());
    }

    [TestMethod]
    public void WhoWaits_GetsTheErrorOrTheEnd()
    {
        var requests = new WindowThreadRequests(static () => { });
        var failed = requests.Ask<bool>(static () => throw new InvalidOperationException("No."), default);
        requests.Run();
        Assert.ThrowsExactly<InvalidOperationException>(() => failed.GetAwaiter().GetResult());

        using var source = new CancellationTokenSource();
        var given = requests.Ask(static () => true, source.Token);
        var late = requests.Ask(static () => true, default);
        source.Cancel();
        Assert.IsTrue(SpinWait.SpinUntil(() => given.IsCanceled, TimeSpan.FromSeconds(10)));
        requests.Close();
        Assert.IsTrue(late.IsCanceled);
        Assert.IsTrue(requests.Ask(static () => true, default).IsCanceled);
    }

    [TestMethod]
    public void WhatIsCanceledBeforeItsTurn_IsNotDone_AndWhatHasBegunEnds()
    {
        var (count, requests) = (0, new WindowThreadRequests(static () => { }));
        using var early = new CancellationTokenSource();
        var given = requests.Ask(() => ++count, early.Token);
        early.Cancel();
        requests.Run();
        Assert.IsTrue(given.IsCanceled);
        Assert.AreEqual(0, count);

        // It is canceled while it runs. Who asks hears that it was done, and does not do it a second time.
        using var late = new CancellationTokenSource();
        var begun = requests.Ask(
            () =>
            {
                late.Cancel();
                return ++count;
            },
            late.Token);
        requests.Run();
        Assert.AreEqual(1, begun.GetAwaiter().GetResult());
    }

    [TestMethod]
    public void Platform_KeepsItsServices()
    {
        using var platform = (SdlPlatform)Desktop.Software;
        var (launcher, clipboard) = (platform.Launcher, platform.Clipboard);
        Assert.AreSame(launcher, platform.Launcher);
        Assert.AreSame(clipboard, platform.Clipboard);
        Assert.IsTrue(launcher.OpenAsync(new Uri("https://example.com/"), new CancellationToken(canceled: true)).IsCanceled);
        Assert.ThrowsExactly<ArgumentException>(() => launcher.OpenAsync(new Uri("page.html", UriKind.Relative)));
    }

    /// <summary>The places in shellapi.h of Windows. Nobody has run the call itself in a test.</summary>
    [TestMethod]
    public void StructureOfWindows_HasItsPlaces()
    {
        if (nint.Size != 8)
        {
            Assert.Inconclusive("The numbers are those of 64 bits.");
        }

        Assert.AreEqual(112, Unsafe.SizeOf<WindowsLauncher.ExecuteInfo>());
        (string Name, int Place)[] places = [("Mask", 4), ("Window", 8), ("Verb", 16), ("File", 24), ("Directory", 40), ("Show", 48), ("Instance", 56), ("HotKey", 88), ("IconOrMonitor", 96), ("Process", 104)];
        foreach (var (name, place) in places)
        {
            Assert.AreEqual(place, (int)Marshal.OffsetOf<WindowsLauncher.ExecuteInfo>(name), name);
        }
    }
}
