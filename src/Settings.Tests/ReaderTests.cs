// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace Settings.Tests;

/// <summary>What somebody hears who does not see the app.</summary>
[TestClass]
public sealed class ReaderTests
{
    [TestMethod]
    public void Search_SaysWhatItHasFound()
    {
        using var bench = new ViewBench();
        var app = bench.App;
        var heard = new List<string>();
        using var reader = app.Inspector.Semantics.Listen(update => heard.AddRange(update.Announcements.Select(static said => said.Text)));
        app.PressKey(Key.F, KeyModifiers.Control);
        app.Type("gatew");
        app.Turn();
        Assert.AreEqual("One setting found: Gateway, Network", heard[^1]);
        app.Type("zz");
        app.Turn();
        Assert.AreEqual("No setting has “gatewzz” in its name or its help", heard[^1]);

        // An empty search is the list of the pages again.
        var count = heard.Count;
        bench.Find(Role.TextBox, "Find a setting").Fill("");
        app.Turn();
        Assert.HasCount(count, heard);
        app.Type("size of");
        app.Turn();
        Assert.AreEqual("2 settings found, the first one: Size of texts, Look", heard[^1]);
    }

    [TestMethod]
    public void WrongValueAndQuestion_AreSaid()
    {
        using var bench = new ViewBench("practice.network");
        var app = bench.App;
        var heard = new List<string>();
        using var reader = app.Inspector.Semantics.Listen(update => heard.AddRange(update.Announcements.Select(static said => said.Text)));
        var gateway = bench.Find(Role.TextBox, "Gateway");
        gateway.Fill("192.168.1");
        app.PressKey(Key.S, KeyModifiers.Control);
        app.Turn();
        CollectionAssert.AreEqual(new[] { "Nothing is saved: one value is wrong" }, heard);
        Assert.AreEqual("Use an address such as 192.168.1.1.", gateway.Error);
        gateway.Fill("192.168.1.7");
        app.PressKey(Key.S, KeyModifiers.Control);
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.FinishMotion();
        Assert.AreEqual("Do the new settings work? Keep them", heard[^1]);
    }
}
