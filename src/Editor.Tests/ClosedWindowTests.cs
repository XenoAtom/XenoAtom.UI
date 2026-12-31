// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Sources;
using XenoAtom.UI;

namespace Editor.Tests;

/// <summary>Something else closes the window while the app waits for the disk to ask a question.</summary>
[TestClass]
[DoNotParallelize]
public class ClosedWindowTests
{
    [TestMethod]
    public void ATabThatWaitsForItsSave_AsksNobodyInAClosedWindow()
    {
        var folder = Path.Join(PracticeDisk.Root, "work");
        var disk = new PracticeDisk(TimeProvider.System);
        disk.Write(Path.Join(folder, "a.txt"), "old");
        using var bench = new EditorBench(disk: disk, folder: folder);
        using var isOpen = new ManualResetEventSlim();
        var text = bench.Open("a.txt").Text;
        bench.App.Type("x");
        disk.Writing = _ => isOpen.Wait(TimeSpan.FromSeconds(20));
        var saving = bench.Get(() => text.SaveAsync());
        bench.App.Run(() =>
        {
            text.Document.Undo();
            bench.Editor.Active.Active!.Tab.RequestClose();

            // Another window keeps the app alive.
            bench.App.Application.Show(new Window("Other"));
            bench.Editor.Context.Window.Close();
        });
        isOpen.Set();
        bench.App.WaitUntil(() => saving.IsCompleted);
        bench.App.Turn();
        bench.App.Turn();
        Assert.IsTrue(bench.Get(() => bench.Session.HasEnded));
    }
}
