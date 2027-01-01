// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>An agent and a test read a table without scrolling, and go to each cell of it.</summary>
[TestClass]
public class CellToolTests
{
    private static Window CreateWindow()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 100_000));
        return new Window("Test")
        {
            Width = 500,
            Height = 500,
            Content = new VStack(
                new CellGrid(CellSource.Create(1_000_000, 1_000, static cell => cell.Column == 3 ? "a|b\nc" : string.Create(CultureInfo.InvariantCulture, $"{cell.Row}/{cell.Column}"))) { Name = "Sheet", Id = "sheet", Height = 200 },
                new DataGrid<int, int>(items, static item => item)
                {
                    Name = "Numbers",
                    Id = "numbers",
                    Height = 200,
                    Columns = { new TextColumn<int>("Number", static item => item.ToString(CultureInfo.InvariantCulture)), new TextColumn<int>("Gone", static item => "gone") { IsVisible = false }, new TextColumn<int>("Double", static item => (item * 2).ToString(CultureInfo.InvariantCulture)) },
                },
                new Button("Save") { Id = "save" }),
        };
    }

    [TestMethod]
    public void AnAgentReadsCellsThatNobodySees()
    {
        using var scope = new ToolScope(CreateWindow);
        var text = scope.Call("ui_cells", """{ "node": "#sheet", "row": 999998, "column": 2, "rows": 5, "columns": 2 }""");
        StringAssert.Contains(text, "1000000 rows and 1000 columns. These are the rows 999998 to 999999 and the columns 2 to 3");
        StringAssert.Contains(text, " | 2: C | 3: D\n999998: 999999 | 999998/2 | a\\|b\\nc\n999999: 1000000 | 999999/2 | a\\|b\\nc");
        text = scope.Call("ui_cells", """{ "node": "#numbers", "row": 50000, "rows": 1 }""");
        StringAssert.Contains(text, " | 0: Number | 1: Double\n50000 | 50000 | 100000");
        StringAssert.Contains(scope.Call("ui_cells", """{ "node": "#numbers", "row": 100000 }"""), "None of them");

        // As much as fits into a message, and where it goes on.
        text = scope.Call("ui_cells", """{ "node": "#sheet", "rows": 10000, "columns": 10 }""");
        var next = int.Parse(text[(text.LastIndexOf("row ", StringComparison.Ordinal) + 4)..].TrimEnd('.', '\n').Split('.')[0], CultureInfo.InvariantCulture);
        Assert.IsInRange(100, 2000, next);
        StringAssert.Contains(text, string.Create(CultureInfo.InvariantCulture, $"\n{next - 1}: {next} | {next - 1}/0"));
        Assert.DoesNotContain(string.Create(CultureInfo.InvariantCulture, $"\n{next}: "), text);
        StringAssert.Contains(scope.CallWithError("ui_cells", """{ "node": "#save" }"""), "no grid");
        _ = scope.CallWithError("ui_cells", """{ "node": "#sheet", "row": -1 }""");
    }

    [TestMethod]
    public void AnAgentGoesToACell_AndTheTestOfItDoesTheSame()
    {
        using var scope = new ToolScope(CreateWindow);
        StringAssert.Contains(scope.Call("ui_act", """{ "node": "#sheet", "action": "go_to_item", "value": "4999,27" }"""), "AB5000");
        StringAssert.Contains(scope.Call("ui_test", """{ "window": "new Window()" }"""), ".GoToCell(4999, 27);");
        StringAssert.Contains(scope.Call("ui_act", """{ "node": "#sheet", "action": "go_to_item", "value": "4999,1000" }"""), "It was not done");
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ATestReadsAndUsesCells_HereAndInAnotherProcess()
    {
        using (var app = new TestApplication(CreateWindow))
        {
            Run(app);
        }

        using var host = new RemoteHost(CreateWindow);
        Run(host.App);

        static void Run(TestScope app)
        {
            var sheet = app.Find(Role.Grid, "Sheet");
            Assert.AreEqual("999999/999", sheet.GetCellText(999_999, 999));
            Assert.AreEqual("80", app.Find(Role.Grid, "Numbers").GetCellText(40, 1));
            Assert.ThrowsExactly<TestFailedException>(() => sheet.GetCellText(0, 1000));
            Assert.ThrowsExactly<TestFailedException>(() => app.Find("save").GetCellText(0, 0));

            sheet.GoToCell(999_999, 999);
            var cell = sheet.Find(Role.Cell);
            Assert.AreEqual(("ALL1000000", "999999/999"), (cell.Name, cell.Value));
            cell.Click();
            Assert.AreEqual("999999/999", cell.Value);
            Assert.ThrowsExactly<TestFailedException>(() => sheet.GoToCell(1_000_000, 0));
        }
    }
}
