// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>The pipette of a Linux desktop. A program plays its portal, because the one of a real desktop needs a person.</summary>
internal static class PipetteChecks
{
    private const string Name = "org.xenoatom.PlayedPortal";

    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(20);

    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("pipette", static _ => AsksThePortal().GetAwaiter().GetResult())];

    private static async Task AsksThePortal()
    {
        if (!OperatingSystem.IsLinux() || Environment.GetEnvironmentVariable("CHECK_PORTAL") is null)
        {
            throw new CheckSkippedException("It needs with-portal.sh, which starts a bus.");
        }

        // Nobody has this name yet, as on a desktop whose portal cannot look at the screen.
        using var closing = new CancellationTokenSource();
        CheckRun.IsTrue(!await new PortalColorSampler(closing.Token, Name).CanPickAsync());
        await Fails(new PortalColorSampler(closing.Token, Name).PickAsync().AsTask());

        var script = DragChecks.FindScript("portal.py");
        using var portal = Process.Start(new ProcessStartInfo("python3", [script, Name]) { RedirectStandardOutput = true })!;
        try
        {
            CheckRun.AreEqual("ready", await portal.StandardOutput.ReadLineAsync().WaitAsync(s_patience));
            var pipette = new PortalColorSampler(closing.Token, Name);
            CheckRun.IsTrue(await pipette.CanPickAsync().AsTask().WaitAsync(s_patience));
            CheckRun.AreEqual<Color?>(Color.FromSrgb(75, 182, 255), await pipette.PickAsync().AsTask().WaitAsync(s_patience));
            CheckRun.AreEqual(null, await pipette.PickAsync().AsTask().WaitAsync(s_patience));

            using var end = new CancellationTokenSource();
            var picked = pipette.PickAsync(end.Token).AsTask();
            await Task.Delay(500);
            CheckRun.IsTrue(!picked.IsCompleted);
            end.Cancel();
            CheckRun.AreEqual("closed", await portal.StandardOutput.ReadLineAsync().WaitAsync(s_patience));
            await IsCanceled(picked);

            // The portal ends before the person has chosen, as when the desktop is updated.
            picked = pipette.PickAsync().AsTask();
            await Task.Delay(500);
            CheckRun.IsTrue(!picked.IsCompleted);
            using (var next = Process.Start(new ProcessStartInfo("python3", [script, Name + "2"]) { RedirectStandardOutput = true })!)
            {
                try
                {
                    // Another one that waits does not hear of it, and ends together with the application.
                    CheckRun.AreEqual("ready", await next.StandardOutput.ReadLineAsync().WaitAsync(s_patience));
                    var other = new PortalColorSampler(closing.Token, Name + "2");
                    CheckRun.AreEqual<Color?>(Color.FromSrgb(75, 182, 255), await other.PickAsync().AsTask().WaitAsync(s_patience));
                    CheckRun.AreEqual(null, await other.PickAsync().AsTask().WaitAsync(s_patience));
                    var waiting = other.PickAsync().AsTask();
                    await Task.Delay(500);
                    portal.Kill();
                    await Fails(picked);
                    CheckRun.IsTrue(!waiting.IsCompleted);
                    closing.Cancel();
                    CheckRun.AreEqual("closed", await next.StandardOutput.ReadLineAsync().WaitAsync(s_patience));
                    await IsCanceled(waiting);
                }
                finally
                {
                    next.Kill();
                    await next.WaitForExitAsync();
                }
            }
        }
        finally
        {
            portal.Kill();
            await portal.WaitForExitAsync();
        }

        static async Task IsCanceled(Task<Color?> picked)
        {
            try
            {
                await picked.WaitAsync(s_patience);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            throw new InvalidOperationException("Nobody waits any more, and still there is an answer.");
        }

        static async Task Fails(Task<Color?> picked)
        {
            try
            {
                await picked.WaitAsync(s_patience);
            }
            catch (IOException)
            {
                return;
            }

            throw new InvalidOperationException("There is no portal, and still an answer.");
        }
    }
}
