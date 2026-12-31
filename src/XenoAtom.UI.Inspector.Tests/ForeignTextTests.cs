// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Tests;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>An app that shows a name of somebody else is looked at.</summary>
[TestClass]
public class ForeignTextTests
{
    [TestMethod]
    public void ARowOfTheTree_ShowsTheNameAsItIs()
    {
        using var app = new WatchedApp("Mail", static () => new Window("Mail") { Width = 300, Height = 200, Content = new TextBlock("photo\u202Egpj.exe").Id("mail") });
        using var bench = new InspectorBench(new SizeF64(1100, 720), Theme.Nocturne, app);
        var node = app.Do(static test => test.Find("mail").Number);
        bench.App.Run(() => _ = bench.Session.RevealAsync($"{node}"));
        bench.WaitForDetails();
        Assert.IsNotNull(bench.Row("TextBlock #mail photo\uFFFDgpj.exe"));
    }
}
