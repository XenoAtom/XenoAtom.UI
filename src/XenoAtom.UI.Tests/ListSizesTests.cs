// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a list keeps of its rows when the theme has other sizes.</summary>
[TestClass]
public sealed class ListSizesTests
{
    [TestMethod]
    public void WithASmallerText_TheListIsAsWideAsANewOne()
    {
        var large = Theme.Nocturne with { TextScale = 2 };
        double small;
        using (var fresh = Show(Theme.Nocturne))
        {
            small = GetWidth(fresh);
        }

        using var app = Show(large);
        var wide = GetWidth(app);
        app.Window.Use(Theme.Nocturne);
        app.Turn();
        Assert.IsLessThan(wide, small);
        Assert.AreEqual(small, GetWidth(app));
        app.Window.Use(large);
        app.Turn();
        Assert.AreEqual(wide, GetWidth(app));
    }

    private static double GetWidth(TestApplication app) => app.Find(Role.List, "Trees").Bounds.Width;

    /// <summary>Two lists share the room that their rows leave, so the width of one shows what it wants.</summary>
    private static TestApplication Show(Theme theme)
    {
        var app = new TestApplication(() => new Window("Test")
        {
            Width = 900,
            Height = 300,
            Content = new HStack(Create("Trees", "Alder", "Douglas fir with a long name"), Create("Birds", "Owl")),
        }.Use(theme));
        app.Turn();
        return app;
    }

    private static Visual Create(string name, params string[] items)
        => new ListView<string, string>(new BindableList<string>(items), static name => name) { ItemContent = static (item, _) => new TextBlock(() => item.Value), Name = name, Height = 120 }.Grow(1);
}
