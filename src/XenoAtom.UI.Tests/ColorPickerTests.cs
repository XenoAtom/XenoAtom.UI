// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A color that somebody writes, or sets with faders.</summary>
[TestClass]
public sealed class ColorPickerTests
{
    private static readonly Color s_accent = Color.FromSrgb(0x4B, 0xB6, 0xFF);

    [TestMethod]
    public void ColorPicker_KeepsTheContract()
        => ControlContract.Verify(static probe => new ColorPicker { Name = "Accent", Value = s_accent }.OnValueCommitted(probe.Acted));

    [TestMethod]
    public void ColorPanel_KeepsTheContract() => ControlContract.Verify(static () => new ColorPanel { Name = "Accent", Value = s_accent, Models = [ColorModel.Rgb], Swatches = [s_accent, Color.FromSrgb(255, 0, 0)] });

    [TestMethod]
    public void ColorPanel_WithModels_KeepsTheContract()
        => ControlContract.Verify(
            static () => new ColorPanel { Name = "Accent", Value = s_accent },
            new ContractOptions().Skip(ContractCheck.Actions, "An arrow changes the part that has the keyboard, and the text has it first."));

    [TestMethod]
    public void ColorPicker_LooksLikeTimbre() => StateSheet.Capture(static () => new ColorPicker { Name = "Accent", Value = s_accent }, new StateSheetOptions { Scale = 2, Skins = [Skin.Default, new DraftSkin()] }).Verify();

    [TestMethod]
    public void ColorPanel_LooksLikeTimbre() => StateSheet.Capture(static () => new ColorPanel { Name = "Accent", Value = s_accent, Model = ColorModel.Oklch, Swatches = [s_accent, Color.FromSrgb(0xC2, 0x5B, 0x3F), Color.FromSrgb(255, 255, 255, 96)], Width = 292 }, new StateSheetOptions
    {
        Scale = 2,
        Densities = [Density.Regular],
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Beyond the screen", static (app, _) => app.Run(() =>
            {
                Fader(app, ColorFaderKind.Chroma).Value = .3;
                Fader(app, ColorFaderKind.Hue).Value = 150;
            })),
            new("Seen through", static (app, _) => app.Run(() => Fader(app, ColorFaderKind.Alpha).Value = 40)),
            new("RGB", static (app, _) => app.Run(() => Panel(app).Model = ColorModel.Rgb)),
            new("In the area with the keyboard", static (app, _) =>
            {
                app.Run(() => Panel(app).Model = ColorModel.Hsv);
                app.PressKey(Key.Tab);
                app.PressKey(Key.Tab);
                app.PressKey(Key.Tab);
                app.PressKey(Key.Down);
            }),
            new("Disabled", static (app, _) => app.Run(() => Panel(app).IsEnabled = false)),
            new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
        ],
    }).Verify();

    [TestMethod]
    public void Faders_AreWhereTheColorIs()
    {
        var color = new State<Color>(s_accent);
        using var app = Show(new ColorPanel(color) { Model = ColorModel.Oklch });
        AssertPlace(app, .746, .143, 242);
        app.Run(() => color.Value = Color.FromSrgb(255, 0, 0));
        AssertPlace(app, .628, .258, 29);
        Assert.AreEqual("#FF0000", Text(app));
        Assert.AreEqual("29 °", app.Find(Role.NumberBox, "Hue").Node.Value);
    }

    [TestMethod]
    public void AGray_KeepsItsHue()
    {
        var color = new State<Color>(s_accent);
        using var app = Show(new ColorPanel(color) { Model = ColorModel.Oklch });
        app.Find(Role.Slider, "Chroma").Fill("0");
        var (red, green, blue, _) = (ColorRgba8)color.Value;
        Assert.AreEqual((red, red), (green, blue));
        Assert.AreEqual(242, Fader(app, ColorFaderKind.Hue).Value, .5);

        // Also through black, and when the app sets another gray.
        app.Find(Role.Slider, "Lightness").Fill("0");
        Assert.AreEqual(Color.FromSrgb(0, 0, 0), color.Value);
        app.Run(() => color.Value = Color.FromSrgb(128, 128, 128));
        Assert.AreEqual(242, Fader(app, ColorFaderKind.Hue).Value, .5);
        app.Find(Role.Slider, "Chroma").Fill("0.1");
        Assert.AreEqual(242, color.Value.ToOklch().HueDegrees, 2);
    }

    [TestMethod]
    public void Faders_StayWhileTheColorIsTheNearestOne()
    {
        var color = new State<Color>(s_accent);
        using var app = Show(new ColorPanel(color) { Model = ColorModel.Oklch });
        app.Find(Role.Slider, "Chroma").Fill("0.3");
        AssertPlace(app, .746, .3, 242);
        Assert.IsLessThan(.2, color.Value.ToOklch().Chroma);

        // The way back leads to the same color, whatever was between.
        app.Find(Role.Slider, "Hue").Fill("150");
        AssertPlace(app, .746, .3, 150);
        app.Find(Role.Slider, "Hue").Fill("242");
        app.Find(Role.Slider, "Chroma").Fill("0.143");
        var (r, g, b, _) = (ColorRgba8)color.Value;
        Assert.AreEqual(0x4B, r, 3);
        Assert.AreEqual(0xB6, g, 3);
        Assert.AreEqual(0xFF, b, 3);
    }

    [TestMethod]
    public void AValueOfAFunction_CannotBeChanged()
    {
        var color = new State<Color>(s_accent);
        using var app = Show(new ColorPanel { Model = ColorModel.Oklch }.Value(() => color.Value));
        var fader = app.Find(Role.Slider, "Hue");
        Assert.IsTrue(fader.Node.States.HasFlag(SemanticStates.ReadOnly));
        Assert.AreEqual(SemanticActions.None, fader.Node.Actions & SemanticActions.SetValue);
        fader.Focus();
        app.PressKey(Key.Right);
        app.Find<ColorArea>().Focus();
        app.PressKey(Key.Left);
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual(s_accent, Panel(app).Value);
        app.Run(() => color.Value = Color.FromSrgb(255, 0, 0));
        Assert.AreEqual("#FF0000", Text(app));
    }

    [TestMethod]
    public void AText_ChangesTheColor()
    {
        var (color, committed) = (new State<Color>(s_accent), 0);
        using var app = Show(new ColorPanel(color) { Model = ColorModel.Oklch }.OnValueCommitted(_ => committed++));
        app.PressKey(Key.Tab);
        app.Type("rebeccapurple");
        Assert.AreEqual(Color.FromSrgb(0x66, 0x33, 0x99), color.Value);
        Assert.AreEqual(0, committed);
        app.PressKey(Key.Enter);
        Assert.AreEqual("#663399", Text(app));
        Assert.AreEqual(1, committed);
        app.PressKey(Key.Enter);
        Assert.AreEqual(1, committed, "Nothing has changed.");

        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("oklch(0.7 0.3 150)");
        app.PressKey(Key.Enter);
        AssertPlace(app, .7, .3, 150);
        Assert.AreEqual(2, committed);
        Assert.IsTrue(Text(app).StartsWith('#'));
    }

    [TestMethod]
    public void AWrongText_ChangesNothing()
    {
        var color = new State<Color>(s_accent);
        using var app = Show(new ColorPanel(color) { Model = ColorModel.Oklch });
        app.PressKey(Key.Tab);
        app.Type("blurple");
        Assert.AreEqual(s_accent, color.Value);
        Assert.AreEqual("Use a color, such as #4BB6FF.", Panel(app).Field.Error);

        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("#FF000080");
        app.PressKey(Key.Enter);
        Assert.IsNull(Panel(app).Field.Error);
        Assert.AreEqual(Color.FromSrgb(255, 0, 0, 128), color.Value);
    }

    [TestMethod]
    public void TheAlphaOfTheApp_Stays()
    {
        var color = new State<Color>(Color.FromSrgb(0x4B, 0xB6, 0xFF, 128));
        using var app = Show(new ColorPanel(color) { Model = ColorModel.Oklch, HasAlpha = false });

        // The area, the strip beside it, and three faders.
        Assert.HasCount(5, app.FindAll(Role.Slider));
        app.Find(Role.Slider, "Hue").Fill("30");
        Assert.AreEqual(128, ((ColorRgba8)color.Value).A);
        Assert.IsTrue(double.IsNaN(Panel(app).BlackTextContrast));
        Assert.AreEqual("Contrast depends on the background", Panel(app).BlackText.Shown!.Text.ToString());
    }

    [TestMethod]
    [DataRow(0x4BB6FF, 9.4, 2.2)]
    [DataRow(0xFFFFFF, 21, 1)]
    [DataRow(0x000000, 1, 21)]
    [DataRow(0x767676, 4.6, 4.5)]
    [DataRow(0x777777, 4.6, 4.4)]
    public void Contrast_SaysWhatCanBeRead(int rgb, double black, double white)
    {
        using var app = Show(new ColorPanel { Name = "Accent", Value = Color.FromSrgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb) });
        Assert.AreEqual((black, white), (Panel(app).BlackTextContrast, Panel(app).WhiteTextContrast));
        Assert.AreEqual((black >= 4.5, white >= 4.5) switch { (true, true) => "Black and white text can be read on it.", (true, _) => "Black text can be read on it, white text cannot.", _ => "White text can be read on it, black text cannot." }, app.Find(Role.Group, "Accent").Node.Help);
    }

    [TestMethod]
    public void Numbers_FollowTheCulture()
    {
        using var app = new TestApplication(() => new Window("Test") { Content = new ColorPanel { Value = s_accent, Model = ColorModel.Oklch } }, new TestOptions { Culture = CultureInfo.GetCultureInfo("de-DE") });
        Assert.AreEqual("0,746", app.Find(Role.NumberBox, "Lightness").Node.Value);
        Assert.AreEqual("Black 9,4:1", Panel(app).BlackText.Shown!.Text.ToString());

        // The text of a color is a code.
        app.Find(Role.TextBox, "Color").Fill("oklch(0.5 0.1 30)");
        AssertPlace(app, .5, .1, 30);
    }

    [TestMethod]
    public void ADrag_ChangesTheColorAtOnce_AndEndsOnce()
    {
        var (color, committed) = (new State<Color>(s_accent), 0);
        using var app = Show(new ColorPanel(color) { Model = ColorModel.Oklch }.OnValueCommitted(_ => committed++));
        var place = app.Find(Role.Slider, "Lightness").Bounds;
        var y = (place.Top + place.Bottom) / 2;
        app.MovePointer(new PointF64(place.Left + 20, y));
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(place.Left + 20, y), Button = PointerButton.Left });
        var last = color.Value;
        for (var x = 30; x < 100; x += 10)
        {
            app.MovePointer(new PointF64(place.Left + x, y));
            Assert.AreNotEqual(last, color.Value);
            Assert.AreEqual(app.Find(Role.TextBox, "Color").Node.Value, Text(app));
            last = color.Value;
        }

        Assert.AreEqual(0, committed);
        app.PressKey(Key.Escape);
        Assert.AreEqual(s_accent, color.Value, "Escape takes it back.");
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(place.Left + 90, y), Button = PointerButton.Left });
        Assert.AreEqual(0, committed);
        app.PressKey(Key.Right);
        Assert.AreEqual(1, committed);
    }

    /// <summary>The color, the texts, the numbers and the tracks are all others in each frame.</summary>
    [TestMethod]
    [DoNotParallelize]
    [DataRow("Lightness")]
    [DataRow("Chroma")]
    [DataRow("Hue")]
    [DataRow("Opacity")]
    [DataRow("Red")]
    [DataRow("Brightness")]
    public void ADrag_AllocatesNothing(string name)
    {
        var color = new State<Color>(s_accent);
        var model = name switch { "Red" => ColorModel.Rgb, "Brightness" => ColorModel.Hsv, _ => ColorModel.Oklch };
        using var app = Show(new ColorPicker(color) { Name = "Accent", Model = model });
        app.Run(Picker(app).Open);
        var place = app.Find(Role.Slider, name).Bounds;
        var y = (place.Top + place.Bottom) / 2;
        app.MovePointer(new PointF64(place.Left + 6, y));
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(place.Left + 6, y), Button = PointerButton.Left });
        Assert.AreEqual(0, app.Allocations(() =>
        {
            for (var x = 6; x < place.Width + 9; x += 9)
            {
                app.MovePointer(new PointF64(place.Left + x, y));
            }
        }));
    }

    [TestMethod]
    public void APanel_KeepsItsSizeDuringADrag()
    {
        var color = new State<Color>(s_accent);
        using var app = Show(new ColorPicker(color) { Name = "Accent", Model = ColorModel.Oklch });
        app.Run(Picker(app).Open);
        var (panel, picker) = (Panel(app).Size, Picker(app).Size);
        foreach (var fader in (ReadOnlySpan<string>)["Lightness", "Chroma", "Hue", "Opacity"])
        {
            for (var i = 0; i <= 20; i++)
            {
                app.Find(Role.Slider, fader).Fill((i / 20d).ToString(CultureInfo.InvariantCulture));
                Assert.AreEqual((panel, picker), (Panel(app).Size, Picker(app).Size));
            }
        }
    }

    [TestMethod]
    public void AColorBeyondSrgb_ComesBackAfterEscape()
    {
        var wide = Color.FromDisplayP3(0, 1, 0);
        var color = new State<Color>(wide);
        using var app = Show(new ColorPanel(color) { Model = ColorModel.Oklch });
        var place = app.Find(Role.Slider, "Hue").Bounds;
        var point = new PointF64(place.Left + 20, (place.Top + place.Bottom) / 2);
        app.MovePointer(point);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = point, Button = PointerButton.Left });
        Assert.AreNotEqual(wide, color.Value);
        app.PressKey(Key.Escape);
        Assert.AreEqual(wide, color.Value);
    }

    [TestMethod]
    public void KeysAlone_ChooseAColor()
    {
        var (color, committed) = (new State<Color>(s_accent), 0);
        using var app = Show(new ColorPicker(color) { Name = "Accent", Model = ColorModel.Oklch }.OnValueCommitted(_ => committed++));
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down);
        Assert.IsTrue(Picker(app).IsOpen);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Tab);
        app.PressKey(Key.PageUp);
        Assert.AreEqual(252, Fader(app, ColorFaderKind.Hue).Value, .5);
        Assert.AreEqual(1, committed);
        app.PressKey(Key.Escape);
        Assert.IsFalse(Picker(app).IsOpen);
        Assert.IsTrue(Picker(app).IsFocused);
        Assert.AreNotEqual(s_accent, color.Value);

        // The faders are still where they were.
        app.PressKey(Key.Space);
        Assert.AreEqual(252, Fader(app, ColorFaderKind.Hue).Value, .5);
    }

    [TestMethod]
    public void AScreenReader_ReadsAndWritesTheColor()
    {
        var (color, committed) = (new State<Color>(s_accent), 0);
        using var app = Show(new ColorPicker(color) { Name = "Accent", Model = ColorModel.Oklch }.OnValueCommitted(_ => committed++));
        var picker = app.Find(Role.ColorPicker, "Accent");
        Assert.AreEqual("#4BB6FF", picker.Node.Value);
        picker.Fill("oklch(0.628 0.2577 29.23)");
        Assert.AreEqual("#FF0000", picker.Node.Value);
        Assert.AreEqual(1, committed);
        picker.Expand();
        Assert.AreEqual("29°", app.Find(Role.Slider, "Hue").Node.Value);
        Assert.HasCount(6, app.FindAll(Role.Slider));
        Assert.AreEqual("100 %", app.Find(Role.Slider, "Opacity").Node.Value);
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Content = content });

    private static ColorPanel Panel(TestApplication app) => app.Find<ColorPanel>().Visual;

    private static ColorPicker Picker(TestApplication app) => app.Find<ColorPicker>().Visual;

    private static ColorFader Fader(TestApplication app, ColorFaderKind kind) => Panel(app).Rows!.Faders.ToArray().First(fader => fader.Kind == kind);

    private static string Text(TestApplication app) => Panel(app).Field.Editor.Text.ToString()!;

    private static void AssertPlace(TestApplication app, double lightness, double chroma, double hue)
    {
        Assert.AreEqual(lightness, Fader(app, ColorFaderKind.Lightness).Value, .001);
        Assert.AreEqual(chroma, Fader(app, ColorFaderKind.Chroma).Value, .001);
        Assert.AreEqual(hue, Fader(app, ColorFaderKind.Hue).Value, .5);
    }
}
