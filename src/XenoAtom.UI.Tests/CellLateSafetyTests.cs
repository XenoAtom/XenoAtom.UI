// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using static XenoAtom.UI.Tests.CellLoadingTests;

namespace XenoAtom.UI.Tests;

/// <summary>Cells that load late and are forgotten again: what is copied, undone and shown while they are not here.</summary>
[TestClass]
public sealed class CellLateSafetyTests
{
    [TestMethod]
    public void AFailure_OfWhatNobodyWantsAnyMore_IsNoFailure()
    {
        var server = new CellServer();
        var pages = new CellPages<string>(new CellAxis(100, 24), new CellAxis(10, 88), server.Load) { PageRows = 20, PageColumns = 5 };
        using var app = TestApplication.Show(new TextBlock("pages"));
        Task? work = null;
        app.Run(() => work = pages.LoadAsync(new CellRange(0, 0, 40, 1)).AsTask());
        Assert.HasCount(2, server.Calls);
        app.Run(() => server.Calls[0].Fail("old"));
        app.Run(pages.Clear);
        server.AnswerAll(app);
        app.Turn();
        Assert.IsTrue(work!.IsCompletedSuccessfully, work.Exception?.ToString());
    }

    [TestMethod]
    public void MoreCellsThanAreKept_AreCopiedCompletely()
    {
        var source = new Remote(new CellServer { IsFast = true }, 50_000, 50, 256);
        var grid = new CellGrid(source);
        using var app = Show(grid);
        Task<bool>? result = null;
        app.Run(() =>
        {
            grid.Selection.Set(new CellRange(100, 0, 6_000, 1));
            grid.Selection.Add(new CellRange(100, 10, 6_000, 1));
            result = grid.CopyAsync();
        });
        app.Turn();
        Assert.IsTrue(result!.IsCompletedSuccessfully && result.Result);
        var lines = app.System.Clipboard.Text!.Split('\n');
        Assert.HasCount(6_000, lines);
        Assert.IsTrue(Array.TrueForAll(lines, static line => line.Trim('\r').Split('\t') is [{ Length: > 0 }, { Length: > 0 }]));
    }

    [TestMethod]
    public void ACellThatIsNotHere_IsNotUndone_AndTheStepIsKept()
    {
        var source = new Remote(new CellServer { IsFast = true }, 10_000, 50, 40);
        var grid = new CellGrid(source) { History = new CellHistory() };
        var refused = new List<string>();
        grid.Refused += (_, e) =>
        {
            refused.Add(e.Message);
            e.IsHandled = true;
        };
        using var app = Show(grid);
        app.Turn();
        app.Type("new");
        app.PressKey(Key.Enter);
        for (var row = 1_000; row < 10_000; row += 1_000)
        {
            app.Run(() => grid.GoTo(new CellPosition(row, 0)));
            app.FinishMotion();
        }

        Assert.IsFalse(source.IsLoaded(default));
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.HasCount(1, refused);
        Assert.IsTrue(grid.History.CanUndo);
    }

    [TestMethod]
    public void TheBar_IsEmpty_WhileItsCellIsNotHere()
    {
        var bar = new TextArea();
        var grid = new CellGrid(new Remote(new CellServer(), 80, 10)) { EditBar = bar };
        grid.Selection.Set(new CellPosition(1, 1));
        using var app = TestApplication.Show(new VStack(bar, grid));
        app.Turn();
        Assert.AreEqual("", bar.Text);
    }

    private static TestApplication Show(CellGrid grid)
    {
        var app = TestApplication.Show(grid);
        app.Run(() => grid.Focus());
        app.Turn();
        return app;
    }
}
