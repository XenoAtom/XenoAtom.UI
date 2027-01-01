// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Sheets.Tests;

/// <summary>What a played user with a real window has found.</summary>
[TestClass]
public sealed class PlayedUserTests
{
    [TestMethod]
    public void TheNextSheet_IsShownAtOnce_AlsoAfterTheListOfCommands()
    {
        using var bench = new SheetsBench();
        bench.App.PressKey(Key.End, KeyModifiers.Control);
        bench.App.PressKey(Key.Home, KeyModifiers.Control);
        bench.App.PressKey(Key.K, KeyModifiers.Control);
        bench.App.PressKey(Key.Escape);
        bench.App.PressKey(Key.PageDown, KeyModifiers.Control);
        Assert.AreEqual(bench.View.Book.Sheets[1], bench.View.Sheet);
        Assert.AreEqual("Loan", bench.Window.Tabs.SelectedTab!.Text);
        Assert.AreSame(bench.View.GetSource(bench.View.Sheet), bench.Grid.Source);
        bench.App.PressKey(Key.PageUp, KeyModifiers.Control);
        Assert.AreEqual("Budget", bench.View.Sheet.Name);
    }

    [TestMethod]
    public void TheFirstCell_ComesIntoView_WithAllThatFollowsIt()
    {
        using var bench = new SheetsBench();
        bench.App.PressKey(Key.End, KeyModifiers.Control);
        Assert.IsGreaterThan(4, bench.Grid.GetView().First.Row);
        bench.App.PressKey(Key.Home, KeyModifiers.Control);
        Assert.AreEqual(new CellPosition(0, 0), bench.Grid.Selection.Active);
        Assert.AreEqual(new CellPosition(4, 1), bench.Grid.GetView().First);
    }

    [TestMethod]
    public void BothKeysThatPeopleKnow_BringAStepBack()
    {
        using var bench = new SheetsBench();
        bench.App.Run(() => bench.Grid.GoTo(Books.At("A60")));
        bench.App.Type("7");
        bench.App.PressKey(Key.Enter);
        foreach (var (key, modifiers) in new[] { (Key.Y, KeyModifiers.Control), (Key.Z, KeyModifiers.Control | KeyModifiers.Shift) })
        {
            bench.App.PressKey(Key.Z, KeyModifiers.Control);
            Assert.AreEqual("", bench.View.Sheet.GetEditText(Books.At("A60")));
            bench.App.PressKey(key, modifiers);
            Assert.AreEqual("7", bench.View.Sheet.GetEditText(Books.At("A60")));
        }
    }
}
