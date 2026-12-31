// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Tests;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>What a row of the tree shows when it has little room.</summary>
[TestClass]
public class TreeRowTests
{
    [TestMethod]
    [DataRow(1100)]
    [DataRow(400)]
    public void ADeepRowCutsItsText_AndNotItsType(int width)
    {
        using var app = new WatchedApp("Deep", CreateDeep);
        using var bench = new InspectorBench(new SizeF64(width, 720), Theme.Nocturne, app);
        var node = app.Do(static test => test.Find("services").Number);
        bench.App.Run(() => _ = bench.Session.RevealAsync($"{node}"));
        bench.WaitForDetails();

        var first = bench.Row("TextBlock #services").FindAll<TextBlock>().Where(static text => text.Bounds.Width > 0).MinBy(static text => text.Bounds.Left)!;
        // "TextBlock" has about 66 in this letter. A text that is cut shows it whole, and something of what comes after it.
        Assert.IsTrue(!first.Visual.IsTrimmed || first.Bounds.Width > 70, $"{first.Bounds.Width}");
        bench.App.Verify($"{width}");
    }

    private static Window CreateDeep()
    {
        Visual content = new VStack(
            new TextBlock("Services of this computer that wait for somebody who starts them").Id("services"),
            new TextBlock("Services of this computer that run"),
            new PasswordBox { Name = "Code for the services of this computer" }.Id("code"));
        for (var i = 0; i < 14; i++)
        {
            content = new VStack(content);
        }

        return new Window("Deep") { Width = 600, Height = 300, Content = content };
    }
}
