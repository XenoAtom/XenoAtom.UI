// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace Settings.Tests;

/// <summary>Somebody pastes a whole file into the search.</summary>
[TestClass]
public sealed class LongSearchTests
{
    [TestMethod]
    public void AMessageHasOnlyTheStartOfIt()
    {
        using var bench = new ViewBench();
        var app = bench.App;
        var heard = new List<string>();
        using var reader = app.Inspector.Semantics.Listen(update => heard.AddRange(update.Announcements.Select(static said => said.Text)));
        app.PressKey(Key.F, KeyModifiers.Control);
        app.Find(Role.TextBox, "Find a setting").Fill(string.Concat(Enumerable.Repeat("a line of code; ", 5_000)));
        app.Turn();
        var shown = app.FindAll(Role.Text).Select(static text => text.Name ?? "").Single(static name => name.StartsWith("No setting has", StringComparison.Ordinal));
        Assert.StartsWith("No setting has “a line of code; a line", shown);
        Assert.EndsWith("…” in its name or its help", shown);
        Assert.IsLessThan(200, shown.Length);
        Assert.AreEqual(shown, heard[^1]);
    }
}
