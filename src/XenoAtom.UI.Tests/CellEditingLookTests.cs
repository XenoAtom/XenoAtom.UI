// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;
using static XenoAtom.UI.Tests.CellEditingTests;

namespace XenoAtom.UI.Tests;

/// <summary>What somebody sees of editing in a <see cref="CellGrid"/>.</summary>
[TestClass]
public sealed class CellEditingLookTests
{
    private static CellGrid Create()
    {
        var notes = new Notes(200, 20);
        notes.Fill(0, 0, "Item January February March\nRent 950 950 950\nFood 412 380 455\nPower 120 118 97\nTravel 60 . 240\nSum 1542 1448 1742");
        var grid = new CellGrid(notes) { Width = 560, Height = 300 };
        grid.Marks.Add(new CellMark(notes, new CellRange(1, 1, 4, 1), ThemeColor.Signal) { HasGround = true });
        grid.Marks.Add(new CellMark(notes, new CellRange(1, 3, 2, 1), ThemeColor.Caution) { HasGround = true });
        return grid;
    }

    [TestMethod]
    public void Editing_LooksLikeTimbre() => StateSheet.Capture(Create, new StateSheetOptions
    {
        Themes = [Theme.Nocturne, Theme.Aubade],
        Skins = [Skin.Default, new DraftSkin()],
        Densities = [Density.Regular],
        States =
        [
            new("The handle, marks and a cut", static (app, _) =>
            {
                Start(app, new CellRange(4, 2, 1, 2));
                app.PressKey(Key.X, KeyModifiers.Control);
                app.Run(() => CellGridTests.FindGrid(app).Selection.Set(new CellRange(1, 2, 2, 1)));
            }),
            new("A field", static (app, _) =>
            {
                Start(app, new CellRange(2, 1, 1, 1));
                app.Type("=SUM(B2:B5)");
            }),
            new("It grows", static (app, _) =>
            {
                Start(app, new CellRange(3, 0, 1, 1));
                app.PressKey(Key.F2);
                app.Type(" and water, which is paid in March");
                app.PressKey(Key.Enter, KeyModifiers.Alt);
                app.Type("second line");
            }),
            new("It is refused", static (app, _) =>
            {
                Start(app, new CellRange(2, 2, 1, 1));
                app.Type("wrong");
                app.PressKey(Key.Enter);
            }),
            new("From right to left", static (app, _) =>
            {
                app.Window.FlowDirection = FlowDirection.RightToLeft;
                Start(app, new CellRange(2, 1, 1, 1));
                app.Type("412");
            }),
            new("The hand goes on", static (app, _) =>
            {
                Start(app, new CellRange(1, 2, 1, 2));
                var grid = CellGridTests.FindGrid(app);
                var bounds = grid.GetBounds(new CellRange(1, 2, 1, 2))!.Value;
                var origin = grid.GetPositionInWindow();
                app.MovePointer(new PointF64(origin.X + bounds.Right, origin.Y + bounds.Bottom));
                app.PointerDown();
                app.MovePointer(At(grid, 7, 3));
            }),
        ],
    }).Verify();

    private static void Start(TestApplication app, CellRange range)
    {
        app.PressKey(Key.Tab);
        app.Run(() => CellGridTests.FindGrid(app).Selection.Set(range));
    }
}
