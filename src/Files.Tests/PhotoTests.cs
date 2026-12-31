// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Sources;
using Pictures;
using XenoAtom.UI.Accessibility;

namespace Files.Tests;

[TestClass]
public sealed class PhotoTests
{
    [TestMethod]
    public void ThePreview_DescribesTheWallpaper()
    {
        using var bench = new FilesBench(new SizeF64(1500, 900), create: PracticeFiles.CreateSample);
        bench.Open("Downloads");
        bench.Row("Wallpaper.jpg").Click();
        bench.PassUntil(() => bench.Files.Preview.Content?.Picture is not null);
        Assert.IsTrue(bench.App.Exists(Role.Image, SamplePhoto.NorthernLight.Description));
    }
}
