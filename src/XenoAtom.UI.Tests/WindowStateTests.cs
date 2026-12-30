// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>An app hears that somebody goes to another one, and comes back.</summary>
[TestClass]
public sealed class WindowStateTests
{
    [TestMethod]
    public void StateChanged_TellsEachChangeOnce()
    {
        using var app = TestApplication.Show(new TextBox());
        var log = new List<WindowState>();
        app.Window.StateChanged += (sender, _) => log.Add(((Window)sender!).State);
        app.Activate();
        app.Activate();
        app.ChangeState(WindowState.None);
        app.Run(() => app.Window.State = WindowState.Maximized);
        CollectionAssert.AreEqual(new[] { WindowState.Active, WindowState.None, WindowState.Maximized }, log);

        // The window is gone, and nobody asks for its state.
        app.Run(app.Window.Close);
        Assert.HasCount(3, log);
    }
}
