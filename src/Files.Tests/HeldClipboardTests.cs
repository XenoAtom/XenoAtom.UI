// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI.Input;

namespace Files.Tests;

/// <summary>The system does not take a path, for example because another program holds the clipboard.</summary>
[TestClass]
public class HeldClipboardTests
{
    [TestMethod]
    public void ThePathOfAFile_StaysWhereItIs_AndTheUserHearsOfIt()
    {
        using var bench = new FilesBench();
        bench.Show(FilesView.List);
        bench.App.Run(() => bench.View.SelectWhenThere([bench.Names[0]]));
        bench.WaitForFiles();
        bench.App.System.Clipboard.Fails = true;
        CopyPath(bench);
        Assert.Contains("The clipboard does not take it", bench.App.GetTree());
        bench.App.System.Clipboard.Fails = false;
        CopyPath(bench);
        Assert.Contains("The path is on the clipboard", bench.App.GetTree());
        Assert.EndsWith(bench.Names[0], bench.App.System.Clipboard.Text);
    }

    private static void CopyPath(FilesBench bench) => bench.App.PressKey(Key.C, KeyModifiers.Control | KeyModifiers.Shift);
}
