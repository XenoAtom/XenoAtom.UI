// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class IconNameTests
{
    /// <summary>What scrolls gives each visual in it an action, which says nothing about the picture.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ButtonWithAnIcon_HasItsName_AlsoInWhatScrolls(bool isScrolled)
    {
        var button = new Button(new Picture { Name = "Save" });
        using var app = new TestApplication(() => new Window("Test") { Content = isScrolled ? new ScrollViewer(button) : button });
        Assert.IsTrue(app.Exists(Role.Button, "Save"));
        Assert.IsFalse(app.Exists(Role.Image, "Save"));
    }

    private sealed class Picture : Visual
    {
        protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Image;
    }
}
