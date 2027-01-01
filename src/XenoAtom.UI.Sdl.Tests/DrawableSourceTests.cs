// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using XenoAtom.UI.Metal;

namespace XenoAtom.UI.Sdl.Tests;

#pragma warning disable CA1416 // These classes of XenoAtom.UI.Metal call nothing of macOS.

/// <summary>The thread that waits for the images of a layer, with a layer that is played. This runs on each system.</summary>
[TestClass]
public sealed class DrawableSourceTests
{
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(30);

    [TestMethod]
    public void TheFirstImage_NeedsNoThread()
    {
        var layer = new Layer(images: 1);
        using (var source = layer.CreateSource())
        {
            Assert.IsTrue(source.TryTake(layer.Size, TimeSpan.Zero, out var image));
            Assert.AreEqual(1, image);
            Assert.AreEqual(Environment.CurrentManagedThreadId, layer.LastThread);
        }

        Assert.IsTrue(layer.HasEnded.IsSet, "Without a thread the layer is free at once.");
    }

    [TestMethod]
    [Timeout(60_000)]
    public void NoFreeImage_DoesNotHoldTheWindow_AndTellsLater()
    {
        var layer = new Layer(images: 1);
        using var source = layer.CreateSource();
        using var ready = new SemaphoreSlim(0);
        source.Ready = () => ready.Release();
        Assert.IsTrue(source.TryTake(layer.Size, TimeSpan.Zero, out _));
        Assert.IsFalse(source.TryTake(layer.Size, TimeSpan.Zero, out var none), "The only image is on the screen.");
        Assert.AreEqual(0, none);
        Assert.AreEqual(0, ready.CurrentCount);
        layer.Free();
        Assert.IsTrue(ready.Wait(s_patience));
        Assert.IsTrue(source.TryTake(layer.Size, TimeSpan.Zero, out var next));
        Assert.AreEqual(2, next);
        Assert.AreNotEqual(Environment.CurrentManagedThreadId, layer.LastThread);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void Patience_WaitsForTheImage()
    {
        var layer = new Layer(images: 1);
        using var source = layer.CreateSource();
        Assert.IsTrue(source.TryTake(layer.Size, TimeSpan.Zero, out _));
        Assert.IsFalse(source.TryTake(layer.Size, TimeSpan.FromMilliseconds(20), out _));
        layer.Free();

        // A monitor cannot wait for so many milliseconds.
        Assert.IsTrue(source.TryTake(layer.Size, TimeSpan.FromDays(25), out var next));
        Assert.AreEqual(2, next);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AMotion_HasItsNextImageReady()
    {
        var layer = new Layer(images: 1000);
        using var source = layer.CreateSource(s_patience);
        for (var i = 1; i <= 5; i++)
        {
            Assert.IsTrue(source.TryTake(layer.Size, s_patience, out var image));
            Assert.AreEqual(i, image);
            source.Prepare(i * 8);
            if (i > 1)
            {
                Assert.IsTrue(SpinWait.SpinUntil(() => source.HasImage, s_patience));
            }
        }

        // One frame now and then, as of a caret, is no motion.
        Assert.IsTrue(source.TryTake(layer.Size, s_patience, out _));
        source.Prepare(540);
        Thread.Sleep(50);
        Assert.AreEqual(6, layer.Calls);
        Assert.IsFalse(source.HasImage);
        Assert.AreEqual(0, layer.Released.Count);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AfterAMotion_TheWindowHoldsNoImage()
    {
        var layer = new Layer(images: 1000);
        using var source = layer.CreateSource(TimeSpan.FromMilliseconds(20));
        Assert.IsTrue(source.TryTake(layer.Size, s_patience, out _));
        source.Prepare(8);
        Assert.IsTrue(source.TryTake(layer.Size, s_patience, out _));
        source.Prepare(16);

        // No other frame comes, so the image goes back, and nobody asks for another one.
        Assert.IsTrue(SpinWait.SpinUntil(() => layer.Released.Count == 1, s_patience));
        Assert.IsFalse(source.HasImage);
        Thread.Sleep(100);
        Assert.AreEqual(3, layer.Calls);
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AFrameThatIsNotNeededAnyMore_LeavesNoImage()
    {
        // The image comes after that, or it is there already.
        foreach (var isLate in new[] { true, false })
        {
            var layer = new Layer(images: 1);
            using var source = layer.CreateSource();
            using var ready = new SemaphoreSlim(0);
            source.Ready = () => ready.Release();
            Assert.IsTrue(source.TryTake(layer.Size, TimeSpan.Zero, out _));
            Assert.IsFalse(source.TryTake(layer.Size, TimeSpan.Zero, out _));
            layer.WaitForCalls(2);
            if (!isLate)
            {
                layer.Free();
                Assert.IsTrue(ready.Wait(s_patience));
                Assert.IsTrue(source.HasImage);
            }

            source.Drop();
            if (isLate)
            {
                layer.Free();
            }

            Assert.IsTrue(SpinWait.SpinUntil(() => layer.Released.Count == 1, s_patience));
            Assert.IsFalse(source.HasImage);
            Assert.AreEqual(0, ready.CurrentCount, "The window needs no frame.");
            Assert.AreEqual(2, layer.Calls, "Nobody asks again.");
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AnImageOfAnotherSize_GoesBack()
    {
        // The window gets another size while the system still waits for an image of the old one.
        var layer = new Layer(images: 1);
        using var source = layer.CreateSource();
        Assert.IsTrue(source.TryTake(layer.Size, TimeSpan.Zero, out _));
        Assert.IsFalse(source.TryTake(layer.Size, TimeSpan.Zero, out _));
        layer.WaitForCalls(2);
        layer.Size = new Size32(20, 20);
        layer.Free();
        layer.Free();
        Assert.IsTrue(source.TryTake(layer.Size, s_patience, out var image));
        Assert.AreEqual(3, image);
        CollectionAssert.AreEqual(new nint[] { 2 }, layer.Released.ToArray());
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ADropWhileTheSystemHoldsTheThread_TakesNoImageFromBefore()
    {
        // The size is the same, but the layer has another device or another kind of pixels since then.
        var layer = new Layer(images: 1);
        using var source = layer.CreateSource();
        Assert.IsTrue(source.TryTake(layer.Size, TimeSpan.Zero, out _));
        Assert.IsFalse(source.TryTake(layer.Size, TimeSpan.Zero, out _));
        layer.WaitForCalls(2);
        source.Drop();
        layer.Free();
        layer.Free();
        Assert.IsTrue(source.TryTake(layer.Size, s_patience, out var image));
        Assert.AreEqual(3, image);
        CollectionAssert.AreEqual(new nint[] { 2 }, layer.Released.ToArray());
    }

    [TestMethod]
    [Timeout(60_000)]
    public void AnEndWhileTheSystemHoldsTheThread_KeepsTheLayerUntilItComesBack()
    {
        var layer = new Layer(images: 1);
        var source = layer.CreateSource();
        var calls = 0;
        source.Ready = () => calls++;
        Assert.IsTrue(source.TryTake(layer.Size, TimeSpan.Zero, out _));
        Assert.IsFalse(source.TryTake(layer.Size, TimeSpan.Zero, out _));
        layer.WaitForCalls(2);
        source.Dispose();
        source.Dispose();
        Assert.IsFalse(layer.HasEnded.IsSet, "The thread still uses the layer.");
        layer.Free();
        Assert.IsTrue(layer.HasEnded.Wait(s_patience));
        CollectionAssert.AreEqual(new nint[] { 2 }, layer.Released.ToArray(), "Nobody shows it any more.");
        Assert.AreEqual(0, calls, "There is no window any more.");
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ALayerWithoutAnImage_IsAskedAgain()
    {
        // After a second the system answers without one, as for a window that nobody sees.
        var layer = new Layer(images: 1) { IsGivingUp = true };
        using var source = layer.CreateSource();
        Assert.IsTrue(source.TryTake(layer.Size, TimeSpan.Zero, out _));
        Assert.IsFalse(source.TryTake(layer.Size, TimeSpan.FromMilliseconds(20), out _));
        layer.WaitForCalls(2);

        // A frame that waits without asking again also finds the image that comes later.
        using var timer = new Timer(_ => layer.Free(), null, 300, Timeout.Infinite);
        Assert.IsTrue(source.TryTake(layer.Size, s_patience, out _));
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ALayerWithoutAnImage_LetsTheWindowAskAgain_ButNotInCircles()
    {
        // This one does not even wait a second.
        var layer = new Layer(images: 1) { IsGivingUp = true };
        using var source = layer.CreateSource();
        using var ready = new SemaphoreSlim(0);
        source.Ready = () => ready.Release();
        Assert.IsTrue(source.TryTake(layer.Size, TimeSpan.Zero, out _));
        var watch = Stopwatch.StartNew();
        for (var i = 0; i < 3; i++)
        {
            Assert.IsFalse(source.TryTake(layer.Size, TimeSpan.Zero, out _));
            Assert.IsTrue(ready.Wait(s_patience), "Nothing else would tell a window that it can ask again.");
        }

        Assert.IsGreaterThanOrEqualTo(250, watch.ElapsedMilliseconds);
        source.TryTake(layer.Size, TimeSpan.Zero, out _);
        source.Drop();
        Thread.Sleep(200);
        Assert.AreEqual(0, ready.CurrentCount, "No frame waits any more.");
    }

    /// <summary>A layer with some images. Each one that is free is given once.</summary>
    private sealed class Layer(int images)
    {
        private readonly SemaphoreSlim _free = new(images);
        private volatile int _calls;
        private int _ended;

        public Size32 Size { get; set; } = new(10, 10);

        public bool IsGivingUp { get; init; }

        public int Calls => _calls;

        public int LastThread { get; private set; }

        public ConcurrentQueue<nint> Released { get; } = new();

        public ManualResetEventSlim HasEnded { get; } = new();

        public DrawableSource CreateSource(TimeSpan? keep = null) => new(Next, Released.Enqueue, () =>
        {
            Assert.AreEqual(1, Interlocked.Increment(ref _ended));
            HasEnded.Set();
        })
        {
            Keep = keep ?? TimeSpan.FromMilliseconds(100),
        };

        public void Free() => _free.Release();

        public void WaitForCalls(int count) => Assert.IsTrue(SpinWait.SpinUntil(() => _calls >= count, s_patience));

        private (nint, Size32) Next()
        {
            // The size is the one at the time of the call.
            var size = Size;
            LastThread = Environment.CurrentManagedThreadId;
            Interlocked.Increment(ref _calls);
            return _free.Wait(IsGivingUp ? TimeSpan.Zero : Timeout.InfiniteTimeSpan) ? (Interlocked.Increment(ref _given), size) : default;
        }

        private int _given;
    }
}
