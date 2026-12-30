// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl.Tests;

public sealed partial class VulkanTests
{
    [TestMethod]
    [Timeout(60_000)]
    public void AWindowThatChangesItsSize_DoesNotWaitForTheDisplay()
    {
        using var graphics = CreateGraphics();
        var display = new Display();
        using (var window = new FakeWindow(graphics, display))
        {
            for (var i = 0; i < 20; i++)
            {
                Draw(window, i, 16);
            }

            Assert.IsTrue(display.HasBegun.Wait(TimeSpan.FromSeconds(30)), "A drag has frames that come one after the other, and their times are read.");
            Assert.IsGreaterThan(0, display.Asked);
            var asked = display.Asked;

            // The user pulls an edge: each frame has another size. The first one ends the wait that runs, and no other one begins.
            for (var i = 0; i < 50; i++)
            {
                Draw(window, i, 17 + i);
            }

            Assert.AreEqual(asked, display.Asked, "Each wait would have to end before the images can be replaced.");
            for (var i = 0; i < 20; i++)
            {
                Draw(window, i, 66);
            }

            Assert.IsGreaterThan(asked, display.Asked, "After that the times are read again.");
        }

        Assert.AreEqual(0, display.Running, "Closing ends the wait.");

        static void Draw(FakeWindow window, int i, int size)
        {
            window.Color = Color.Parse(i % 2 == 0 ? "#ff0000" : "#00ff00");
            Assert.AreEqual(PresentResult.Shown, window.Present(size: size));
        }
    }

    /// <summary>A display that never shows a frame. As with XenoAtom.Graphics, the waits for it end when the images are replaced, and that waits for them.</summary>
    private sealed class Display
    {
        private readonly object _lock = new();
        private int _generation;

        /// <summary>Gets how often somebody wanted to wait.</summary>
        public int Asked { get; private set; }

        public int Running { get; private set; }

        public ManualResetEventSlim HasBegun { get; } = new();

        public ulong? Ask(ulong id)
        {
            Asked++;
            return id;
        }

        public bool Wait(ulong id)
        {
            lock (_lock)
            {
                var generation = _generation;
                Running++;
                HasBegun.Set();
                while (generation == _generation)
                {
                    Monitor.Wait(_lock);
                }

                Running--;
                Monitor.PulseAll(_lock);
                return true;
            }
        }

        public void EndWaits()
        {
            lock (_lock)
            {
                _generation++;
                Monitor.PulseAll(_lock);
                while (Running > 0)
                {
                    Monitor.Wait(_lock);
                }
            }
        }
    }
}
