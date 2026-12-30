// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Mcp.Tests;

[TestClass]
public sealed class WaitTests
{
    [TestMethod]
    public void WhatGoesWhileSomebodyWaits_IsHeard()
    {
        var isShown = new State<bool>(true);
        using var scope = new ToolScope(() => new Window("Test") { Content = new VStack(new If(() => isShown.Value, () => new Button("Busy"))) });
        var waiting = scope.Client.WaitAsync(new WaitQuery(new NodeFilter("Button", "busy"), IsGone: true));
        TurnUntil(scope, () => scope.App.Inspector.Semantics.RunCount > 0);
        Assert.IsFalse(waiting.IsCompleted);
        isShown.Value = false;
        Assert.IsTrue(scope.Wait(waiting).IsMet);
        TurnUntil(scope, () => scope.App.Inspector.Semantics.RunCount == 0);
    }

    [TestMethod]
    public void AValueThatComes_IsHeard()
    {
        var count = new State<int>(0);
        using var scope = new ToolScope(() => new Window("Test") { Content = new TextBlock(() => $"Count {count.Value}") });
        var waiting = scope.Client.WaitAsync(new WaitQuery(new NodeFilter(Text: "Count 2")));
        TurnUntil(scope, () => scope.App.Inspector.Semantics.RunCount > 0);
        count.Value = 1;
        scope.App.Turn();
        Assert.IsFalse(waiting.IsCompleted);
        count.Value = 2;
        Assert.AreEqual("Count 2", scope.Wait(waiting).Node!.Name);
    }

    [TestMethod]
    public void APanelThatComes_IsHeard()
    {
        // It is only in the visual tree, of which there are no updates.
        var isShown = new State<bool>(false);
        using var scope = new ToolScope(() => new Window("Test") { Content = new VStack(new If(() => isShown.Value, () => new HStack())) });
        var waiting = scope.Client.WaitAsync(new WaitQuery(new NodeFilter(Type: "HStack")));
        for (var i = 0; i < 10; i++)
        {
            scope.App.Turn();
        }

        isShown.Value = true;
        Assert.IsTrue(scope.Wait(waiting).IsMet);
        Assert.AreEqual(0, scope.App.Inspector.Semantics.RunCount);
    }

    /// <summary>The call comes from another thread.</summary>
    private static void TurnUntil(ToolScope scope, Func<bool> condition)
    {
        var end = Environment.TickCount64 + 20_000;
        while (!condition())
        {
            Assert.IsLessThan(end, Environment.TickCount64, "It has not come.");
            scope.App.Turn();
        }
    }
}
