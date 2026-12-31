// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Sources;
using XenoAtom.UI.Controls;

namespace Editor.Tests;

/// <summary>Somebody chooses a tab and presses a key before the next frame has brought its editor.</summary>
[TestClass]
[DoNotParallelize]
public class EarlyBarTests
{
    [TestMethod]
    public void ABarOfAnEditorThatIsNotThereYet_DoesNotOpen()
    {
        var folder = Path.Join(PracticeDisk.Root, "work");
        var disk = new PracticeDisk(TimeProvider.System);
        disk.Write(Path.Join(folder, "a.txt"), "one");
        disk.Write(Path.Join(folder, "b.txt"), "two");
        using var bench = new EditorBench(disk: disk, folder: folder);
        var first = bench.Open("a.txt");
        var line = bench.App.FindAll<StatusItem>().Select(static node => node.Visual).First(static item => item.Command?.Text == "Go to a line");
        var second = bench.Open("b.txt");
        Assert.IsTrue(bench.Get(() => line.IsEffectivelyEnabled), "The button of a file that has just been opened works.");

        // The other tab is chosen, and the key comes in the same turn.
        bench.App.Run(() =>
        {
            bench.Editor.Active.Tabs.SelectedTab = bench.Editor.Active.Files.First(tab => tab.View == first).Tab;
            Assert.IsNull(first.Editor.Window);
            line.Command!.Execute(line);
            Assert.IsNull(first.Editor.CornerPart);
        });
        bench.App.Turn();
        bench.App.Run(() => line.Command!.Execute(line));
        Assert.IsNotNull(bench.Get(() => first.Editor.CornerPart));
        Assert.IsNull(bench.Get(() => second.Editor.CornerPart));
    }
}
