// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;

namespace Editor.Tests;

/// <summary>Somebody pastes a whole file into the filter of the folder.</summary>
[TestClass]
public sealed class LongFilterTests
{
    [TestMethod]
    public void AMessageHasOnlyTheStartOfIt()
    {
        using var bench = new EditorBench();
        var app = bench.App;
        app.Find(Role.SearchBox, "Filter files").Fill(string.Concat(Enumerable.Repeat("a line of code; ", 5_000)));
        app.Advance(TimeSpan.FromSeconds(1));
        var shown = app.FindAll(Role.Text).Select(static text => text.Name ?? "").Single(static name => name.StartsWith("No open folder", StringComparison.Ordinal));
        Assert.StartsWith("No open folder has a file with “a line of code; a line", shown);
        Assert.EndsWith("…”", shown);
        Assert.IsLessThan(200, shown.Length);
    }
}
