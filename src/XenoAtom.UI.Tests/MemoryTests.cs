// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a visual takes while a window shows it. The benchmarks have the exact numbers, and these tests notice when much is added.</summary>
[TestClass]
public sealed class MemoryTests
{
    public static IEnumerable<object[]> Kinds =>
    [
        // The budget of a visual in the plans. It draws nothing, so its picture does not count.
        ["Quiet", (Func<Visual>)(static () => new Quiet()), 700],
        ["Probe", (Func<Visual>)(static () => new Probe(10, 10)), 1300],
        ["VStack", (Func<Visual>)(static () => new VStack()), 900],
        ["TextBlock", (Func<Visual>)(static () => new TextBlock("Stop")), 2400],
        ["Button", (Func<Visual>)(static () => new Button("Stop")), 6000],
    ];

    [TestMethod]
    [DynamicData(nameof(Kinds))]
    [DoNotParallelize]
    public void Visual_TakesNoMoreThanItsBudget(string name, Func<Visual> create, int budget)
    {
        if (AppContext.TryGetSwitch("XenoAtom.Reactive.CheckNotifications", out var isChecked) && isChecked)
        {
            Assert.Inconclusive("The check remembers each read, which needs memory.");
        }

        // What the first ones need for all does not count, such as glyphs and pools.
        _ = Measure(create);

        // The rest of the process can allocate meanwhile, or give back what earlier tests have left: 8 KB are 16 bytes for each visual. So the one in the middle counts.
        Span<long> all = [Measure(create), Measure(create), Measure(create), Measure(create), Measure(create)];
        all.Sort();
        var bytes = all[all.Length / 2];
        Assert.IsTrue(bytes <= budget, $"{name} takes {bytes} bytes, and {budget} are planned.");
        Assert.IsTrue(bytes > budget / 2, $"{name} takes {bytes} bytes. Lower the budget of {budget}.");
    }

    private static long Measure(Func<Visual> create)
    {
        const int Count = 500;
        var stack = new VStack();
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 200, Content = stack });

        stack.Add(create());
        app.Turn();
        var before = GC.GetTotalMemory(forceFullCollection: true);
        for (var i = 0; i < Count; i++)
        {
            stack.Add(create());
        }

        app.Turn();
        return (GC.GetTotalMemory(forceFullCollection: true) - before) / Count;
    }

    private sealed class Quiet : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(10, 10));

        protected override void OnArrange(ArrangeContext context)
        {
        }

        protected override void OnRender(DrawContext context)
        {
        }
    }
}
