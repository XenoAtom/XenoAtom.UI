// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.AccessKit.Tests;

/// <summary>A text to read, with its links.</summary>
[TestClass]
public class ReaderTextTests
{
    [TestMethod]
    public void ALink_IsAThingOfItsOwn()
    {
        var bridge = new ModelBridge();
        using var app = new TestApplication(
            () => new Window("Test")
            {
                Content = new Paragraph("Read ", new ParagraphRun("the guide") { Link = new Uri("https://example.com") }),
            },
            new TestOptions { ScreenReaders = bridge });
        app.Turn();
        var model = bridge.Window.Model;
        var link = model.Find("the guide");
        Assert.AreEqual("Read the guide", model.Nodes.Single(node => node.Children.Contains(link.Id)).Label);
    }
}
