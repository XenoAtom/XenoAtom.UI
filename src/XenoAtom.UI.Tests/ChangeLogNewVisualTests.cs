// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the change log does with a visual whose constructor still runs.</summary>
[TestClass]
public sealed class ChangeLogNewVisualTests
{
    /// <summary>The label of the control gets its text in the constructor of the base class. The function of the text cannot run before the control is complete.</summary>
    [TestMethod]
    public void AControl_ThatIsMadeWhileTheLogListens_Works()
    {
        var isShown = new State<bool>(false);
        using var app = TestApplication.Show(new If(() => isShown.Value, static () => new Select<int>(24, 16, 24) { Name = "Bits" }));
        using var listening = app.Inspector.Changes.Listen();
        app.Run(() => isShown.Value = true);
        Assert.AreEqual("24", app.Find(Role.ComboBox, "Bits").Value);
    }

    /// <summary>Nobody knows what a visual is before it is in a window, so the log tells no value of it. In the window it does.</summary>
    [TestMethod]
    public void ValuesOfAVisual_AreToldWhenItIsInAWindow()
    {
        var isShown = new State<bool>(false);
        TextBlock? text = null;
        using var app = TestApplication.Show(new If(() => isShown.Value, () => text = new TextBlock("Before")));
        using var listening = app.Inspector.Changes.Listen();
        app.Run(() => isShown.Value = true);
        Assert.IsFalse(app.Inspector.Changes.GetEntries().Any(static entry => entry.Name == "Text" && entry.NewValue is not null));

        app.Run(() => text!.Text = "After");
        Assert.IsTrue(app.Inspector.Changes.GetEntries().Any(static entry => entry is { Name: "Text", Kind: ChangeKind.Write, IsSecret: false } && entry.NewValue!.Contains("After", StringComparison.Ordinal)));
    }
}
