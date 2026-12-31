// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using Files.Shell;
using XenoAtom.UI;

namespace Files.Tests;

/// <summary>What stays when a window of the app closes and another one is open.</summary>
[TestClass]
public class EndTests
{
    [TestMethod]
    public void AClosedWindow_IsGone_AndNothingFollowsTheThemeAnyMore()
    {
        using var bench = new FilesBench();
        bench.App.ExpectCollected(OpenAndClose(bench));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference OpenAndClose(FilesBench bench)
    {
        FilesWindow files = null!;
        Window second = null!;
        bench.App.Run(() =>
        {
            second = FilesWindow.Create(SmallDisk.Create(Application.Current.TimeProvider), store: null, folder: null, out files);
            second.Width = 560;
            Application.Current.Show(second);
        });
        bench.PassUntil(() => files.Active.Pane.View.Items.Count > 0);

        // There is no room beside the list, so the preview takes its place, and this depends on the size of the letters.
        bench.App.Run(() => Assert.IsTrue(second.Commands.First(static command => command.Text == "Show preview").Execute()));
        bench.Pass(1);
        Assert.IsTrue(files.ShowsPreviewInFront);
        bench.App.Run(second.Close);
        return new WeakReference(second);
    }
}
