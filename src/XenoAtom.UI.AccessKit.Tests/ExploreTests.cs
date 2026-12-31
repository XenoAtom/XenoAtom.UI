// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.AccessKit.Tests;

[TestClass]
public class ExploreTests
{
    public static IEnumerable<object[]> Pages => PageList.All.Select(static page => new object[] { page.Name });

    /// <summary>After each update, AccessKit has a tree that it accepts, and the same as somebody who comes now.</summary>
    [TestMethod]
    [DynamicData(nameof(Pages))]
    public void EachPage_IsRightForAScreenReader(string name)
    {
        Explore(new ModelBridge(), name, seed: name.Length + 100, static features => features);
        Explore(new ModelBridge { IsForLinux = true }, name, seed: name.Length + 200, static features => features & ~PlatformFeatures.Popups);
    }

    private static void Explore(ModelBridge bridge, string name, int seed, Func<PlatformFeatures, PlatformFeatures> choose)
    {
        var options = new TestOptions { ScreenReaders = bridge, WaitsForImages = true };
        TestApplication.Explore(() => MainWindow.Create(new GalleryOptions { Page = name }), seed, actions: 60, options with { Features = choose(options.Features) });
        Assert.IsNull(bridge.Failure, $"{bridge.Failure}");
        Assert.IsTrue(bridge.Windows.TrueForAll(static window => window.Updates.Count > 0));
    }
}
