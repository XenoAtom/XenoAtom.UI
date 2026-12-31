// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Which visuals are on the way of an event.</summary>
[TestClass]
public sealed class EventRouteTests
{
    /// <summary>Such as a control that an app sets up before it shows it.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WithoutAWindow_AllAreOnTheWay(bool isKey)
    {
        var source = new TextBlock("Source");
        var panel = new VStack(source);
        using var route = new EventRoute(source, isKey);
        Assert.AreEqual(2, route.Count);
        Assert.AreSame(source, route[0]);
        Assert.AreSame(panel, route[1]);
    }

    [TestMethod]
    public void OneThatHasLeftTheWindow_IsNotOnTheWay()
    {
        var source = new TextBlock("Source");
        var panel = new VStack(source);
        using var app = new TestApplication(() => new Window("Test") { Content = panel });
        app.Run(() =>
        {
            using var route = new EventRoute(source, isKey: true);
            Assert.AreSame(source, route[0]);
            panel.Remove(source);
            Assert.IsNull(route[0]);
            Assert.AreSame(panel, route[1]);
        });
    }
}
