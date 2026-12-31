// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.Loader;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docs.Tests;

namespace Shots;

/// <summary>An example of the guide that a picture shows.</summary>
/// <param name="Page">The name of the page, such as <c>lists</c>.</param>
/// <param name="Block">The number of the block of C# in the page. The first one is 0.</param>
/// <param name="Changes">What the picture has in the place of a text of the page, such as a window for the <c>null!</c> that stands for the one of the reader.</param>
internal sealed record Example(string Page, int Block, params (string Old, string New)[] Changes)
{
    /// <summary>Gets what runs in the place of the block. It uses the types and values of the page. It is for a block that only has a type.</summary>
    public string? Code { get; init; }

    /// <summary>Runs the example.</summary>
    /// <returns>The windows and visuals that it has created and that are in no other one, in their order.</returns>
    public IReadOnlyList<Visual> Run() => GuideCode.Run(this);

    /// <summary>Runs the example and gets its visual. Several come below each other.</summary>
    public Visual Create() => Run().Where(static visual => visual is not Window).ToArray() switch
    {
        [] => throw new InvalidOperationException($"The block {Block} of {Page} creates no visual."),
        [var visual] => visual,
        var visuals => new VStack(visuals) { Spacing = 16 },
    };
}

/// <summary>Runs the code of a page of the guide, so a picture always shows the code above it.</summary>
public static class GuideCode
{
    private static readonly ConcurrentDictionary<string, Lazy<byte[]>> s_assemblies = new();

    // A block runs on the thread of its app, and several apps run at once
    [ThreadStatic]
    private static List<Visual>? s_seen;

    /// <summary>Runs a block of a page.</summary>
    internal static IReadOnlyList<Visual> Run(Example example)
    {
        // Each app gets objects of its own, also those that a page keeps in a field.
        var key = $"{example.Page}\n{example.Code}\n{string.Join('\n', example.Changes)}";
        var bytes = s_assemblies.GetOrAdd(key, _ => new Lazy<byte[]>(() => Compile(example))).Value;
        var assembly = new AssemblyLoadContext(example.Page, isCollectible: true).LoadFromStream(new MemoryStream(bytes));
        var blocks = Read(example).Blocks.Index().Where(static item => item.Item.Language == "csharp").ToArray();
        var number = blocks[example.Code is null ? example.Block : ^1].Index;
        var run = assembly.GetType($"Docs.Page0.Block{number}")?.GetMethod("Run", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"The block {example.Block} of {example.Page} has no statements to run.");
        s_seen = [];
        try
        {
            // An example that waits for an answer goes on in the app
            if ((Task)run.Invoke(null, BindingFlags.DoNotWrapExceptions, null, null, null)! is { IsFaulted: true } task)
            {
                task.GetAwaiter().GetResult();
            }

            return [.. s_seen.Distinct().Where(static visual => visual.Parent is null)];
        }
        finally
        {
            s_seen = null;
        }
    }

    /// <summary>Gets an object that a block has created. The code of the page calls it.</summary>
    /// <param name="value">The object.</param>
    public static void See(object? value)
    {
        if (value is Visual visual)
        {
            s_seen?.Add(visual);
        }
    }

    /// <summary>Gets a span, which is no object.</summary>
    public static void See<T>(ReadOnlySpan<T> value)
    {
    }

    private static DocPage Read(Example example)
    {
        var path = $"site/docs/{example.Page}.md";
        var text = Repository.Read(path);
        foreach (var (old, changed) in example.Changes)
        {
            text = text.Contains(old, StringComparison.Ordinal) ? text.Replace(old, changed, StringComparison.Ordinal) : throw new InvalidOperationException($"{path} does not have the text: {old}");
        }

        return new DocPage(path, example.Code is null ? text : $"{text}\n```csharp\n{example.Code}\n```\n");
    }

    private static byte[] Compile(Example example)
    {
        var assembly = new MemoryStream();

        // Not on the thread of the app, which waits for it here
        var problems = Task.Run(() => PageCompiler.CompileAsync([Read(example)], assembly, "global::Shots.GuideCode.See")).GetAwaiter().GetResult();
        return assembly.Length > 0 ? assembly.ToArray() : throw new InvalidOperationException($"{example.Page} does not compile:\n{string.Join('\n', problems)}");
    }
}
