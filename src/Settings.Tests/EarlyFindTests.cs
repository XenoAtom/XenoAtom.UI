// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Accessibility;

namespace Settings.Tests;

/// <summary>Somebody looks for a setting while the window changes, or when it is gone.</summary>
[TestClass]
public sealed class EarlyFindTests
{
    [TestMethod]
    public void FindBeforeTheListHasItsPlace_DoesNothing()
    {
        using var bench = new ViewBench("look");
        bench.App.Run(() =>
        {
            // From now on there is no room for the list, and the button that opens it comes with the next frame.
            var app = Application.Current;
            app.Use(app.Theme with { TextScale = 2 });
            bench.View.FindCommand.Execute(bench.View);
        });
        var fields = bench.App.FindAll(Role.TextBox).Count;
        bench.App.Run(() => bench.View.FindCommand.Execute(bench.View));
        Assert.HasCount(fields + 1, bench.App.FindAll(Role.TextBox));
    }

    [TestMethod]
    public void FindInAWindowThatHasClosed_DoesNothing()
    {
        using var bench = new ViewBench("look", new SizeF64(420, 640));
        bench.App.Run(() =>
        {
            bench.App.Window.Close();
            bench.View.FindCommand.Execute(bench.View);
        });
    }
}
