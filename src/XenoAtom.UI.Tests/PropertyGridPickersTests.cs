// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Dates, times and colors among the properties of a control.</summary>
[TestClass]
public sealed class PropertyGridPickersTests
{
    [TestMethod]
    public void ADate_IsChosenInAMonth()
    {
        var picker = new DatePicker { Value = new DateOnly(2027, 1, 7) };
        using var app = Show(picker);
        var row = app.Find(Role.DatePicker, "Value");
        row.Focus();
        app.PressKey(Key.Down, KeyModifiers.Alt);
        app.PressKey(Key.Right);
        app.PressKey(Key.Enter);
        Assert.AreEqual(new DateOnly(2027, 1, 8), picker.Value);

        // It can be missing, so an empty field is no date.
        row.Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.PressKey(Key.Delete);
        app.PressKey(Key.Enter);
        Assert.IsNull(picker.Value);

        // This one is always there.
        var last = app.Find(Role.DatePicker, "Maximum");
        last.Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("2027-12-31");
        app.PressKey(Key.Enter);
        Assert.AreEqual(new DateOnly(2027, 12, 31), picker.Maximum);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.PressKey(Key.Delete);
        app.PressKey(Key.Enter);
        Assert.AreEqual(new DateOnly(2027, 12, 31), picker.Maximum);
        app.Find(Role.Button, "Reset Maximum").Click();
        Assert.AreEqual(DateOnly.MaxValue, picker.Maximum);
    }

    [TestMethod]
    public void ATime_IsWrittenAsTheCultureDoes()
    {
        var picker = new TimePicker { Value = new TimeOnly(9, 30) };
        using var app = Show(picker);
        app.Find(Role.TimePicker, "Value").Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("5pm");
        app.PressKey(Key.Enter);
        Assert.AreEqual(new TimeOnly(17, 0), picker.Value);
        Assert.IsTrue(app.Exists(Role.TimePicker, "Minimum"));
    }

    [TestMethod]
    public void AColor_IsChosenInAPanel()
    {
        var picker = new ColorPicker { Value = Color.FromSrgb(0x4B, 0xB6, 0xFF) };
        using var app = Show(picker);
        var row = app.Find(Role.ColorPicker, "Value");
        Assert.AreEqual("#4BB6FF", row.Node.Value);
        row.Click();
        app.Find(Role.TextBox, "Color").Focus();
        app.PressKey(Key.A, KeyModifiers.Control);

        // The grid does not know whether the control wants an alpha, so it takes one.
        app.Type("#C25B3F80");
        app.PressKey(Key.Enter);
        Assert.AreEqual((ColorRgba8)Color.FromSrgb(0xC2, 0x5B, 0x3F, 0x80), (ColorRgba8)picker.Value);
    }

    /// <summary>As in <c>doc/values.md</c>.</summary>
    [TestMethod]
    public void ANamedRow_TakesAPicker()
    {
        var accent = new State<Color>(Color.FromSrgb(0x4B, 0xB6, 0xFF));
        var grid = new PropertyGrid(new Property<Color>("Accent", accent, static accent => new ColorPicker(accent)) { Default = Color.FromSrgb(0, 0, 0) });
        using var app = new TestApplication(() => new Window("Test") { Content = grid });
        Assert.AreEqual("#4BB6FF", app.Find(Role.ColorPicker, "Accent").Node.Value);
        app.Find(Role.Button, "Reset Accent").Click();
        Assert.AreEqual("#000000", app.Find(Role.ColorPicker, "Accent").Node.Value);
    }

    [TestMethod]
    public void Pickers_LookLikeTimbre() => StateSheet.Capture(static () =>
    {
        var (day, time, color) = (new State<DateOnly?>(new DateOnly(2027, 1, 7)), new State<TimeOnly>(new TimeOnly(9, 30)), new State<Color>(Color.FromSrgb(0x4B, 0xB6, 0xFF)));
        return new Plate(new PropertyGrid(
            new Property<DateOnly?>("Start", day, static day => new DatePicker(day)),
            new Property<TimeOnly>("Time", time, static time => new TimePicker(time)) { Default = new TimeOnly(9, 0) },
            new Property<Color>("Accent", color, static color => new ColorPicker(color)),
            new TextProperty("Title", new State<string>("Mixer")))) { Width = 300 };
    }, new StateSheetOptions { States = [ControlState.Normal, ControlState.Disabled, new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft)] }).Verify();

    private static TestApplication Show(Visual control)
        => new(() => new Window("Test") { Width = 500, Height = 1400, Content = new VStack(control, new PropertyGrid(PropertyList.Of(control)).Grow(1)) { VerticalAlignment = VerticalAlignment.Stretch } }, new TestOptions { Culture = CultureInfo.GetCultureInfo("en-US") });
}
