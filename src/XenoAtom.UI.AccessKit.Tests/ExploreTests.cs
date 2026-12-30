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
        var bridge = new ModelBridge();
        var options = new TestOptions { ScreenReaders = bridge };
        TestApplication.Explore(() => MainWindow.Create(new GalleryOptions { Page = name }), seed: name.Length + 100, actions: 60, options);
        TestApplication.Explore(() => MainWindow.Create(new GalleryOptions { Page = name }), seed: name.Length + 200, actions: 60, options with { Features = options.Features & ~PlatformFeatures.Popups });
        Assert.IsNull(bridge.Failure, $"{bridge.Failure}");
        Assert.IsTrue(bridge.Windows.TrueForAll(static window => window.Updates.Count > 0));
    }
}
