// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class SceneBuffersTests
{
    [TestMethod]
    public void NewestScene_Wins()
    {
        var buffers = new SceneBuffers();
        Assert.IsFalse(buffers.TryTake());
        for (var i = 1; i <= 3; i++)
        {
            buffers.Back.Reset(default, default, i, i);
            buffers.Publish();
        }

        Assert.IsTrue(buffers.TryTake());
        Assert.AreEqual(3, buffers.Front.MetricsVersion);
        Assert.IsFalse(buffers.TryTake());
        Assert.AreEqual(3, buffers.Front.MetricsVersion);
    }

    [TestMethod]
    public void TwoThreads_NeverShareAScene()
    {
        const int Count = 300_000;
        var buffers = new SceneBuffers();
        var pool = new SegmentPool();
        var writer = Task.Run(() =>
        {
            for (var i = 1; i <= Count; i++)
            {
                var scene = buffers.Back;
                scene.Reset(default, default, i, i);
                var segment = pool.Rent();
                segment.Areas.Add(new PointerArea(RectF64.FromSize(0, 0, 10, 10), i));
                scene.Add(segment, default);
                segment.Release();
                buffers.Publish();
            }
        });
        long last = 0;
        while (last < Count)
        {
            if (!buffers.TryTake())
            {
                Assert.IsTrue(!writer.IsFaulted, $"{writer.Exception}");
                continue;
            }

            var version = buffers.Front.MetricsVersion;
            Assert.IsTrue(version > last, $"{version} after {last}");
            last = version;

            // The writer has no way to the scene that the reader has, so what is in it belongs together.
            Assert.AreEqual((int)version, buffers.Front.HitTest(new PointF64(5, 5)));
        }

        writer.GetAwaiter().GetResult();
    }

    [TestMethod]
    public void HitTest_FindsWhatIsOnTop()
    {
        var pool = new SegmentPool();
        var scene = new Scene();
        var (below, above) = (pool.Rent(), pool.Rent());
        below.Areas.Add(new PointerArea(RectF64.FromSize(0, 0, 100, 100), 1));
        below.Areas.Add(new PointerArea(RectF64.FromSize(10, 10, 50, 50), 2));
        above.Areas.Add(new PointerArea(RectF64.FromSize(0, 0, 10, 10), 3));
        scene.Add(below, default);
        scene.Add(above, new PointF64(40, 40));
        Assert.AreEqual(1, scene.HitTest(new PointF64(5, 5)));
        Assert.AreEqual(2, scene.HitTest(new PointF64(15, 15)));
        Assert.AreEqual(3, scene.HitTest(new PointF64(45, 45)));
        Assert.AreEqual(0, scene.HitTest(new PointF64(100, 100)));
    }
}
