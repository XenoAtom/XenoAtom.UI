// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Sources;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace Editor.Tests;

/// <summary>A file that is no text has a page in the place of its editor, so nothing works in an editor that nobody sees.</summary>
[TestClass]
[DoNotParallelize]
public class UnreadableTests
{
    [TestMethod]
    public void AFileWithoutAText_HasNoCommandsForOne()
    {
        using var bench = new EditorBench();
        bench.App.Run(() => ((PracticeDisk)bench.Disk).Write(bench.Folder.GetPath("picture.bin"), [0, 1, 2, 0, 0, 255, 254, 0]));
        var view = bench.Open("picture.bin");
        Assert.IsNotNull(bench.Get(() => view.Text.Document.LoadError));
        Assert.IsNull(bench.Get(() => view.Editor.Window));

        Assert.IsFalse(bench.App.Find(Role.Button, "Find in this file").IsEnabled);
        Assert.IsEmpty(bench.App.FindAll(Role.Button, "1:1"), "Nobody sees a line.");
        bench.App.Run(() => bench.Editor.Context.Commands.RunCommand.Execute());
        bench.App.Type("Go to line");
        bench.App.PressKey(Key.Enter);
        bench.App.FinishMotion();
    }
}
