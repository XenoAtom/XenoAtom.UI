// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;

namespace SystemApp.Tests;

/// <summary>What ends with the window.</summary>
[TestClass]
public class EndTests
{
    /// <summary>The window also goes without a question, such as with its owner. Then nobody measures any more.</summary>
    [TestMethod]
    public void AWindowThatTheAppCloses_EndsTheMeasuring()
    {
        using var bench = new SystemBench();
        bench.Pass(2);
        var window = bench.App.Window;
        bench.App.Run(() =>
        {
            Application.Current.Show(new Window("Another") { Width = 100, Height = 100 });
            window.Close();
        });
        var last = bench.Session.Snapshot;
        bench.App.Advance(TimeSpan.FromSeconds(5));
        Assert.AreSame(last, bench.Session.Snapshot);
    }
}
