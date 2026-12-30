// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Tests;

namespace Files.Tests;

/// <summary>How the app looks while somebody changes files. Each picture was looked at before it was accepted.</summary>
[TestClass]
public class ActionViewTests
{
    [TestMethod]
    public void TheMenuOfAFile()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.Row("Garden.txt").RightClick();
        bench.App.FinishMotion();
        bench.App.Verify();
    }

    [TestMethod]
    [DataRow("File")]
    [DataRow("Edit")]
    public void AMenuOfTheWindow(string name)
    {
        using var bench = new FilesBench(theme: Theme.Aubade);
        bench.Open("Letters");
        bench.Row("Garden.txt").Click();
        bench.App.Find(Role.MenuItem, name).Click();
        bench.App.FinishMotion();
        bench.App.Verify(name);
    }

    [TestMethod]
    [DataRow(1200, 752, true)]
    [DataRow(420, 420, false)]
    public void AQuestion(int width, int height, bool isDark)
    {
        using var bench = new FilesBench(new SizeF64(width, height), isDark ? Theme.Nocturne : Theme.Aubade);
        bench.Disk.Write("Code/Garden.txt", "another");
        bench.Disk.Write("Code/Contract.pdf", "another");
        bench.Open("Letters");
        bench.App.Find(Role.Grid, "Files").Focus();
        bench.App.PressKey(Key.A, KeyModifiers.Control);
        bench.App.PressKey(Key.C, KeyModifiers.Control);
        bench.Open("Code");
        bench.App.Find(Role.Grid, "Files").Focus();
        bench.App.PressKey(Key.V, KeyModifiers.Control);
        bench.PassUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);
        bench.App.FinishMotion();
        bench.App.Verify($"{width}");
    }

    [TestMethod]
    [DataRow(1200, 752, false)]
    [DataRow(420, 420, true)]
    public void ANameThatIsNotAllowed(int width, int height, bool isDark)
    {
        using var bench = new FilesBench(new SizeF64(width, height), isDark ? Theme.Nocturne : Theme.Aubade);
        bench.Open("Letters");
        bench.Row("Garden.txt").Click();
        bench.App.PressKey(Key.F2);
        bench.App.PressKey(Key.A, KeyModifiers.Control);
        bench.App.Type("a/b");
        bench.App.PressKey(Key.Enter);
        bench.App.FinishMotion();
        bench.App.Verify($"{width}");
    }

    [TestMethod]
    public void WhatTheTrashDoesNotTake()
    {
        using var bench = new FilesBench();
        bench.Disk.Main.HasTrash = false;
        bench.Open("Letters");
        bench.Row("Garden.txt").Click();
        bench.App.PressKey(Key.Down, KeyModifiers.Shift);
        bench.App.PressKey(Key.Delete);
        bench.PassUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);
        bench.App.FinishMotion();
        bench.App.Verify();
    }

    [TestMethod]
    public void Deleted()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.Row("Garden.txt").Click();
        bench.App.PressKey(Key.Delete);
        bench.PassUntil(() => bench.Names.Length == 2 && bench.App.FindAll(Role.Button, static node => node.Name == "Undo: Delete Garden.txt").Count == 1);
        bench.App.FinishMotion();
        bench.App.Verify();
    }
}
