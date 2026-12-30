// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Benchmarks;

/// <summary>Measures the memory of visuals that a window shows.</summary>
internal static class Memory
{
    private const int Count = 1000;

    private static readonly (string Name, Func<Visual> Create)[] s_kinds =
    [
        ("A visual that only fills its place", static () => new Box()),
        ("An empty `VStack`", static () => new VStack()),
        ("A `TextBlock`", static () => new TextBlock("Stop")),
        ("A `Button` with a text", static () => new Button("Stop")),
        ("A row with a text and a button", static () => new HStack(new TextBlock("12"), new Button("Stop"))),
    ];

    /// <summary>Writes a table: what one visual takes, in a stack with 1,000 of them.</summary>
    public static void Run()
    {
        Console.WriteLine("| Visual | Alone | In a window |");
        Console.WriteLine("| :--- | ---: | ---: |");
        foreach (var (name, create) in s_kinds)
        {
            var (alone, shown) = Measure(create);
            Console.WriteLine($"| {name} | {alone:N0} bytes | {shown:N0} bytes |");
        }
    }

    /// <summary>Shows visuals until a key is pressed, so that a tool can look at the heap.</summary>
    public static void Wait(int kind)
    {
        var stack = new VStack();
        using var app = new BenchmarkApplication(new Window("Memory") { Width = 800, Height = 600, Content = stack });
        for (var i = 0; i < Count; i++)
        {
            stack.Add(s_kinds[kind].Create());
        }

        app.Turn();
        Console.WriteLine($"{Environment.ProcessId}: {Count} times {s_kinds[kind].Name}");
        Console.ReadLine();
    }

    private static (long Alone, long Shown) Measure(Func<Visual> create)
    {
        var stack = new VStack();
        using var app = new BenchmarkApplication(new Window("Memory") { Width = 800, Height = 600, Content = stack });

        // What the first ones need for all, such as glyphs and pools, does not count.
        stack.Add(create());
        app.Turn();
        var before = GC.GetTotalMemory(forceFullCollection: true);
        var visuals = new Visual[Count];
        for (var i = 0; i < Count; i++)
        {
            visuals[i] = create();
        }

        var alone = GC.GetTotalMemory(forceFullCollection: true) - before;
        foreach (var visual in visuals)
        {
            stack.Add(visual);
        }

        app.Turn();
        app.Turn();
        var shown = GC.GetTotalMemory(forceFullCollection: true) - before;
        GC.KeepAlive(visuals);
        return (alone / Count, shown / Count);
    }

    /// <summary>The smallest visual: a size and a color.</summary>
    private sealed class Box : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(10, 10));

        protected override void OnArrange(ArrangeContext context)
        {
        }

        protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, ThemeColor.Accent);
    }
}
