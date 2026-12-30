// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public class PropertyNameColorTests
{
    [TestMethod]
    public void AName_HasItsColor_AndTheOthersThatOfTheTheme()
    {
        using var app = new TestApplication(static () => new Window("Values")
        {
            Content = new PropertyGrid(new TextProperty("Name", new State<string>("Mixer")) { NameColor = ThemeColor.SignalInk }, new TextProperty("Note", new State<string>(""))),
        });
        app.Run(() =>
        {
            var rows = app.FindAll<PropertyRow>();
            Assert.AreEqual(ThemeColor.SignalInk, ((TextBlock)rows[0].Visual.LabelPart).Color);
            Assert.AreEqual(ThemeColor.Inherited, ((TextBlock)rows[1].Visual.LabelPart).Color);
        });
    }
}
