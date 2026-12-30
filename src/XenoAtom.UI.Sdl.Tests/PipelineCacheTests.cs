// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Vulkan;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>When the file with the pipelines is written. <see cref="VulkanTests"/> has the same with a GPU.</summary>
[TestClass]
public sealed class PipelineCacheTests
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"XenoAtom.UI.{Guid.NewGuid():N}");

    [TestCleanup]
    public void Clean() => File.Delete(_file);

    [TestMethod]
    public void OneMorePipeline_IsWritten_AlsoInALargeFile()
    {
        var cache = new PipelineCache(_file);
        cache.OnCreated(8_000_000);
        cache.Save(new byte[8_000_000]);
        Assert.IsFalse(File.Exists(_file), "Nothing is new.");

        // The first popup needs few pipelines.
        cache.Save(new byte[8_020_000]);
        Assert.AreEqual(8_020_000, new FileInfo(_file).Length);
        File.Delete(_file);
        cache.Save(new byte[8_020_000]);
        Assert.IsFalse(File.Exists(_file));
    }

    [TestMethod]
    public void EmptyPath_IsAnError() => Assert.ThrowsExactly<ArgumentException>(() => new VulkanGraphics("").Dispose());
}
