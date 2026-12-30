// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Tests;

/// <summary>The pointer looks into the scene that the user sees, so the application must not fill this one again.</summary>
[TestClass]
public sealed class SceneBuffersShownTests
{
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void SceneThatIsSeen_IsNotFilled(int scenesPerFrame)
    {
        var buffers = new SceneBuffers();
        Publish(buffers, 1);
        Assert.IsTrue(buffers.TryTake());
        Assert.IsTrue(buffers.SetShown());

        // The window takes newer scenes, but it has no image for them.
        var number = 1;
        for (var i = 0; i < 6; i++)
        {
            for (var j = 0; j < scenesPerFrame; j++)
            {
                Publish(buffers, ++number);
            }

            Assert.IsTrue(buffers.TryTake());
            Assert.AreEqual(number, buffers.Front.Number);
            Assert.AreEqual(1, buffers.Shown.Number);
        }

        Assert.IsTrue(buffers.SetShown());
        Assert.AreEqual(number, buffers.Shown.Number);
        Assert.IsFalse(buffers.SetShown());
    }

    private static void Publish(SceneBuffers buffers, long number)
    {
        Assert.AreNotSame(buffers.Shown, buffers.Back);
        Assert.AreNotSame(buffers.Front, buffers.Back);
        buffers.Back.Reset(default, new WindowMetrics(new SizeF64(1, 1), new Size32(1, 1), 1), 1, number);
        buffers.Publish();
    }
}
