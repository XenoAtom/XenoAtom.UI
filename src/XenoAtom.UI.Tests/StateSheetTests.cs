// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The looks of each control of today, in files that a person looks at.</summary>
[TestClass]
public sealed class StateSheetTests
{
    // At a larger scale the files in git would be three times as large.
    private static readonly StateSheetOptions s_small = new() { Scale = 1 };

    [TestMethod]
    public void Button() => StateSheet.Capture(static () => new Button("Save"), s_small).Verify();

    [TestMethod]
    public void PrimaryButton() => StateSheet.Capture(static () => new Button("Save").Primary(), s_small).Verify();

    [TestMethod]
    public void TextBox() => StateSheet.Capture(static () => new TextBox { Name = "Host", Width = 90, Text = "melody" }, s_small).Verify();

    [TestMethod]
    public void OwnStates_AndOneTheme()
    {
        var text = new ControlState("Written", static (app, node) => node.Fill("music"));
        var sheet = StateSheet.Capture(static () => new TextBox { Name = "Host", Width = 90 }, new StateSheetOptions { States = [ControlState.Normal, text], Themes = [Theme.Aubade], Densities = [Density.Regular], Scale = 1 });
        sheet.Verify();
        Assert.ThrowsExactly<ArgumentException>(static () => StateSheet.Capture(static () => new Button("Go"), new StateSheetOptions { Themes = [] }));
    }

    [TestMethod]
    public void PasswordBox() => StateSheet.Capture(static () => new PasswordBox { Name = "Password", Width = 90 }, s_small with { States = [ControlState.Normal, new ControlState("Written", static (app, node) => node.Fill("example")), ControlState.Focused, ControlState.Disabled] }).Verify();

    [TestMethod]
    public void ATextThatNobodyUses_HasOneState()
    {
        var one = StateSheet.Capture(static () => new TextBlock("Text"), new StateSheetOptions { Themes = [Theme.Nocturne], Densities = [Density.Regular] });
        var same = StateSheet.Capture(static () => new TextBlock("Text"), new StateSheetOptions { Themes = [Theme.Nocturne], Densities = [Density.Regular], States = [ControlState.Normal] });
        Assert.IsTrue(Inspection.BitmapComparison.Compare(one, same).IsEqual);
    }
}
