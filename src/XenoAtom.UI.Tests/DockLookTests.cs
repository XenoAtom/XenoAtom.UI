// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>How a docking area looks, and what each control has to do.</summary>
[TestClass]
public sealed class DockLookTests
{
    private static readonly ControlState s_above = new("Above", static (app, _) => app.Find(Role.ToggleButton, "Mixer").Click());

    private static readonly ControlState s_active = new("Active", static (app, _) =>
    {
        app.Activate();
        app.Find(Role.Tab, "Mixer").Click();
    });

    [TestMethod]
    public void ADockView_KeepsTheContract() => ControlContract.Verify(static () =>
    {
        // The arrows choose a tab in the first place that Tab goes to, and with a strip that would be its icons.
        var view = Create(DockStripMode.Folded);
        view.Layout = new DockLayout(view.Layout.Documents);
        return view;
    });

    [TestMethod]
    public void ADockView_LooksLikeTimbre() => StateSheet.Capture(static () => Create(DockStripMode.Always), new StateSheetOptions { States = [ControlState.Normal, ControlState.Disabled] }).Verify();

    [TestMethod]
    public void AFoldedTool_LooksLikeASheetAboveTheOthers() => StateSheet.Capture(static () => Create(DockStripMode.Folded), new StateSheetOptions { States = [ControlState.Normal, s_above] }).Verify();

    /// <summary>It stands apart from the text below it, also in a high contrast, and shows whether the user works with it.</summary>
    [TestMethod]
    public void AFloatingPane_LooksLikeWhatLiesAbove() => StateSheet.Capture(static () =>
    {
        var view = Create(DockStripMode.Folded);
        view.CanHaveWindows = false;
        view.Layout = new DockLayout(view.Layout.Documents).Show("mixer", DockPlace.Floating(RectF64.FromSize(150, 60, 200, 110)));
        return view;
    }, new StateSheetOptions { States = [ControlState.Normal, s_active] }).Verify();

    private static DockView Create(DockStripMode strips) => new(static key => key.Name switch
    {
        "mixer" => new DockPane("Mixer", static () => new TextBlock("8 channels")) { Icon = Icons.Faders, Tint = ThemeColor.Ok },
        "takes" => new DockPane("Takes", static () => new TextBlock("12 takes")) { Icon = Icons.Folder, Tint = ThemeColor.Signal, Badge = "12" },
        "render" => new DockPane("Render", static () => new TextBlock("Bar 38")) { Icon = Icons.Clock, Progress = .6 },
        "messages" => new DockPane("Messages", static () => new TextBlock("Full")) { Icon = Icons.Message, Badge = "3", WantsAttention = true },
        _ => new DockPane(key.Name, static () => new TextBlock("Verse")) { IsDocument = true, IsChanged = key.Name == "Song 8" },
    })
    {
        Name = "Song", Width = 420, Height = 200, Strips = strips,
        Layout = new DockLayout(new DockGroup(new DockItem("Song 7") { IsPinned = true }, "Song 8", new DockItem("Song 9") { IsPreview = true })).WithTools(DockSide.Left, new DockGroup("takes", "mixer"), 130)
            .WithTools(DockSide.Right, new DockGroup("render", "messages"), 130)
            .Fold(DockSide.Left, strips == DockStripMode.Folded).Fold(DockSide.Right, true),
    };
}
