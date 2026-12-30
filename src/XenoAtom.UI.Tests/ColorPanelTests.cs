// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.InteropServices;
using XenoAtom.Drawing;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>The area, the models, the numbers, the colors that are one press away, and the clipboard of a <see cref="ColorPanel"/>.</summary>
[TestClass]
public sealed class ColorPanelTests
{
    private static readonly Color s_accent = Color.FromSrgb(0x4B, 0xB6, 0xFF);
    private static readonly Color s_red = Color.FromSrgb(255, 0, 0);

    /// <summary>What a person can copy, in the forms of a style sheet, of code and of a chat.</summary>
    [TestMethod]
    [DataRow("#C25B3F", "#C25B3F")]
    [DataRow(" \r\n#c25b3f\n", "#C25B3F")]
    [DataRow("C25B3F", "#C25B3F")]
    [DataRow("#C25B3F;", "#C25B3F")]
    [DataRow("\"#C25B3F\"", "#C25B3F")]
    [DataRow("'#c25b3f',", "#C25B3F")]
    [DataRow("0xC25B3F", "#C25B3F")]
    [DataRow("#C54", "#CC5544")]
    [DataRow("#C548", "#CC554488")]
    [DataRow("#C25B3F80", "#C25B3F80")]
    [DataRow("color: #c25b3f;", "#C25B3F")]
    [DataRow("rgb(194, 91, 63)", "#C25B3F")]
    [DataRow("rgba(194 91 63 / 50%)", "#C25B3F80")]
    [DataRow("hsl(120, 100%, 50%)", "#00FF00")]
    [DataRow("hsla(120, 100%, 50%, 0.5)", "#00FF0080")]
    [DataRow("hsv(120 100% 100%)", "#00FF00")]
    [DataRow("oklch(62.8% 0.2577 29.23)", "#FF0000")]
    [DataRow("Tomato", "#FF6347")]
    public void EachForm_IsPasted(string text, string expected)
    {
        var (color, commits) = (new State<Color>(s_accent), 0);
        using var app = Show(new ColorPicker(color) { Name = "Accent" }.OnValueCommitted(_ => commits++));
        app.System.Clipboard.Text = text;
        app.PressKey(Key.Tab);
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual((expected, 1, false), (app.Find(Role.ColorPicker, "Accent").Node.Value, commits, app.Find<ColorPicker>().Visual.IsOpen));
    }

    /// <summary>Wherever the keyboard is, the color of the clipboard is one key away.</summary>
    [TestMethod]
    [DataRow("Field")]
    [DataRow("Format")]
    [DataRow("Area")]
    [DataRow("Strip")]
    [DataRow("Before")]
    [DataRow("Models")]
    [DataRow("Fader")]
    [DataRow("Number")]
    [DataRow("Swatch")]
    public void EachPart_TakesAPastedColor(string part)
    {
        var (color, commits) = (new State<Color>(s_accent), 0);
        using var app = Show(new ColorPanel(color) { Name = "Accent", Swatches = [s_red] }.OnValueCommitted(_ => commits++));
        app.System.Clipboard.Text = "color: #C25B3F;";
        FocusPart(app, part);
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("#C25B3F", Hex(color));
        app.PressKey(Key.Tab);
        Assert.AreEqual(1, commits);

        // What is no color changes nothing. In the field somebody sees it as a wrong text.
        app.System.Clipboard.Text = "a letter";
        FocusPart(app, part);
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual(("#C25B3F", 1), (Hex(color), commits));
    }

    [TestMethod]
    public void ANumberInANumberField_IsANumber()
    {
        var color = new State<Color>(s_accent);
        using var app = Show(new ColorPanel(color));
        app.System.Clipboard.Text = "10";
        FocusPart(app, "Number");
        app.PressKey(Key.V, KeyModifiers.Control);
        app.PressKey(Key.Enter);
        Assert.AreEqual("#0AB6FF", Hex(color));
    }

    [TestMethod]
    public void ACommandKey_PastesOnAMac()
    {
        var color = new State<Color>(s_accent);
        using var app = new TestApplication(() => new Window("Test") { Content = new ColorPicker(color) }, new TestOptions { KeyboardStyle = KeyboardStyle.Mac });
        app.System.Clipboard.Text = "#FF0000";
        app.PressKey(Key.Tab);
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual(s_accent, color.Value);
        app.PressKey(Key.V, KeyModifiers.System);
        Assert.AreEqual(s_red, color.Value);
    }

    [TestMethod]
    public void Copy_WritesTheFormThatIsShown()
    {
        var color = new State<Color>(s_accent);
        using var app = Show(new ColorPicker(color) { Model = ColorModel.Hsl });
        app.PressKey(Key.Tab);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("#4BB6FF", app.System.Clipboard.Text);
        app.Run(() => app.Find<ColorPicker>().Visual.TextFormat = ColorTextFormat.Model);
        app.PressKey(Key.C, KeyModifiers.Control);
        var text = app.System.Clipboard.Text!;
        Assert.StartsWith("hsl(204", text);
        Assert.IsTrue(ColorText.TryRead(text, out var point));
        Assert.AreEqual((ColorRgba8)s_accent, point.Rgba);
    }

    [TestMethod]
    public void TheMenu_CopiesAndPastes()
    {
        var color = new State<Color>(s_accent);
        using var app = Show(new VStack(new ColorPicker(color) { Name = "Button" }, new ColorPanel(color) { Name = "Panel" }));
        app.Find(Role.ColorPicker, "Button").RightClick();
        app.Find(Role.MenuItem, "Copy").Click();
        Assert.AreEqual("#4BB6FF", app.System.Clipboard.Text);
        app.System.Clipboard.Text = "red";
        app.Find<ColorArea>().RightClick();
        app.Find(Role.MenuItem, "Paste").Click();
        Assert.AreEqual(s_red, color.Value);
    }

    [TestMethod]
    public void WithoutAlpha_ATextIsTakenWithoutIt()
    {
        var color = new State<Color>(Color.FromSrgb(0, 0, 255, 0x40));
        using var app = Show(new ColorPicker(color) { HasAlpha = false });
        app.System.Clipboard.Text = "#FF000080";
        app.PressKey(Key.Tab);
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("#FF000040", Hex(color), "The alpha is the one of the app.");
    }

    [TestMethod]
    public void AClickIntoTheText_SelectsAll()
    {
        using var app = Show(new ColorPanel { Value = s_accent });
        app.Find(Role.TextBox, "Color").Click();
        app.Type("red");
        app.PressKey(Key.Enter);
        Assert.AreEqual(s_red, Panel(app).Value);
    }

    [TestMethod]
    public void APastedColor_CanBeUndoneInTheField()
    {
        var color = new State<Color>(s_accent);
        using var app = Show(new ColorPanel(color));
        app.System.Clipboard.Text = "\"#FF0000\"";
        FocusPart(app, "Field");
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual(s_red, color.Value);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual((ColorRgba8)s_accent, (ColorRgba8)color.Value);
    }

    [TestMethod]
    [DataRow(ColorModel.Rgb, false)]
    [DataRow(ColorModel.Hsv, true)]
    [DataRow(ColorModel.Oklch, false)]
    [DataRow(ColorModel.Oklch, true)]
    public void TheArea_FollowsThePointer(ColorModel model, bool isRightToLeft)
    {
        var (color, commits) = (new State<Color>(s_accent), 0);
        using var app = Show(new ColorPanel(color) { Model = model }.OnValueCommitted(_ => commits++));
        app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        app.Turn();
        var (area, bounds) = (app.Find<ColorArea>().Visual, app.Find<ColorArea>().Bounds);
        PointF64 At(double x, double y) => new(bounds.Left + (bounds.Width * x), bounds.Top + (bounds.Height * y));
        Press(app, At(.5, .5));
        for (var i = 0; i <= 8; i++)
        {
            var place = At(.1 + (i * .1), .9 - (i * .1));
            app.MovePointer(place);
            var center = area.Handle.Center;
            Assert.AreEqual(place.X, bounds.Left + center.X, .5);
            Assert.AreEqual(place.Y, bounds.Top + center.Y, .5);
            Assert.AreEqual(app.Find(Role.TextBox, "Color").Node.Value, Hex(color));
        }

        Assert.AreEqual(0, commits);
        Release(app, At(.9, .1));
        Assert.AreEqual(1, commits);

        // Beyond the edge it stays at the end, and white is in the corner where a line begins.
        Press(app, At(.5, .5));
        app.MovePointer(At(isRightToLeft ? 1.2 : -.2, -.2));
        Release(app, At(isRightToLeft ? 1.2 : -.2, -.2));
        Assert.AreEqual("#FFFFFF", Hex(color));
        Assert.AreEqual(2, commits);
    }

    [TestMethod]
    public void EscapeInTheArea_TakesTheDragBack()
    {
        var (color, commits) = (new State<Color>(s_accent), 0);
        using var app = Show(new ColorPicker(color).OnValueCommitted(_ => commits++));
        app.Run(app.Find<ColorPicker>().Visual.Open);
        var center = app.Find<ColorArea>().Bounds.Center;
        Press(app, center);
        Assert.AreNotEqual(s_accent, color.Value);
        app.PressKey(Key.Escape);
        Assert.AreEqual((s_accent, true), (color.Value, app.Find<ColorPicker>().Visual.IsOpen));
        Release(app, center);
        Assert.AreEqual(0, commits);
    }

    [TestMethod]
    public void TheArea_IsMovedWithKeys()
    {
        var (color, commits) = (new State<Color>(Color.FromHsl(204, 1, .25)), 0);
        using var app = Show(new ColorPanel(color) { Model = ColorModel.Hsv }.OnValueCommitted(_ => commits++));
        FocusPart(app, "Area");
        var (saturation, brightness) = Get();
        Expect(Key.Left, KeyModifiers.None, -1, 0);
        Expect(Key.Left, KeyModifiers.Shift, -10, 0);
        Expect(Key.Right, KeyModifiers.None, 1, 0);
        Expect(Key.Up, KeyModifiers.None, 0, 1);
        Expect(Key.Up, KeyModifiers.Shift, 0, 10);
        Expect(Key.PageDown, KeyModifiers.None, 0, -10);
        Expect(Key.Home, KeyModifiers.None, -100, 0);
        Expect(Key.End, KeyModifiers.None, 100, 0);
        Assert.AreEqual(8, commits);

        (double, double) Get() => (Panel(app).GetPoint(ColorModel.Hsv).Second, Panel(app).GetPoint(ColorModel.Hsv).Third);

        void Expect(Key key, KeyModifiers modifiers, double side, double up)
        {
            app.PressKey(key, modifiers);
            var (newSide, newUp) = Get();
            Assert.AreEqual(Math.Clamp(saturation + side, 0, 100), newSide, 1, $"{key}");
            Assert.AreEqual(Math.Clamp(brightness + up, 0, 100), newUp, 1, $"{key}");
            (saturation, brightness) = (newSide, newUp);
        }
    }

    /// <summary>The picture is small and mixes colors, and nobody can see it: a color is at most 3 of 255 away from the one that a press there chooses.</summary>
    [TestMethod]
    [DataRow(ColorModel.Hsv)]
    [DataRow(ColorModel.Oklch)]
    public void TheArea_ShowsTheColorsThatItHas(ColorModel model)
    {
        for (var hue = 0; hue < 360; hue += 30)
        {
            using var app = Show(new ColorPanel { Value = model == ColorModel.Oklch ? Color.FromOklch(.5, .02, hue) : Color.FromHsl(hue, 1, .1), Model = model });
            var (area, bounds) = (app.Find<ColorArea>().Visual, app.Find<ColorArea>().Bounds);
            app.SetScale(2);
            var picture = app.Capture().ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque);
            var count = 0;
            for (var x = 13; x < bounds.Width - 12; x += 11)
            {
                for (var y = 13; y < bounds.Height - 12; y += 11)
                {
                    // Not at the edge of what the screen shows, where a line can be, and not at the handle.
                    if ((new PointF64(x, y) - area.Handle.Center) is { Width: < 14 and > -14, Height: < 14 and > -14 } || !IsInside(x - 5, y) || !IsInside(x + 5, y) || !IsInside(x, y - 5) || !IsInside(x, y + 5))
                    {
                        continue;
                    }

                    count++;
                    area.TryGetColor(new PointF64(x, y), out var color);
                    var (expected, actual) = ((ColorRgba8)color, MemoryMarshal.Read<ColorRgba8>(picture.Pixels[(((int)((bounds.Top + y) * 2) * picture.Stride) + ((int)((bounds.Left + x) * 2) * 4))..]));
                    Assert.IsLessThanOrEqualTo(3, Math.Max(Math.Abs(expected.R - actual.R), Math.Max(Math.Abs(expected.G - actual.G), Math.Abs(expected.B - actual.B))), $"{hue} {x} {y}: {expected} {actual}");
                }
            }

            Assert.IsGreaterThan(40, count);

            bool IsInside(double x, double y) => area.TryGetColor(new PointF64(x, y), out _);
        }
    }

    [TestMethod]
    public void TheArea_SaysBothValues()
    {
        using var app = Show(new ColorPanel { Value = s_accent });
        var node = app.Find(Role.Slider, "Saturation and brightness");
        Assert.AreEqual("Saturation 71 %, Brightness 100 %", node.Node.Value);
        node.Fill("0");
        Assert.AreEqual("#FFFFFF", Hex(Panel(app).Value));
        app.Run(() => Panel(app).Model = ColorModel.Oklch);
        Assert.AreEqual("Chroma 0.000, Lightness 1.000", app.Find(Role.Slider, "Chroma and lightness").Node.Value);
    }

    /// <summary>In OKLCH the color, the picture of the area for another hue, and what the screen cannot show are all others in each frame.</summary>
    [TestMethod]
    [DoNotParallelize]
    [DataRow(ColorModel.Rgb, false)]
    [DataRow(ColorModel.Rgb, true)]
    [DataRow(ColorModel.Oklch, false)]
    [DataRow(ColorModel.Oklch, true)]
    public void ADrag_AllocatesNothing(ColorModel model, bool isStrip)
    {
        var color = new State<Color>(s_accent);
        using var app = Show(new ColorPicker(color) { Name = "Accent", Model = model, TextFormat = ColorTextFormat.Model, Swatches = [s_accent, s_red] });
        app.Run(app.Find<ColorPicker>().Visual.Open);
        var bounds = isStrip ? app.Find(Role.Slider, "Hue strip").Bounds : app.Find<ColorArea>().Bounds;
        Press(app, new PointF64(bounds.Left + 4, bounds.Top + 4));
        Assert.AreEqual(0, app.Allocations(() =>
        {
            for (var i = 0; i <= 30; i++)
            {
                app.MovePointer(new PointF64(bounds.Left + (bounds.Width * i / 30), bounds.Top + (bounds.Height * (i * 7 % 31) / 30)));
            }
        }));
    }

    /// <summary>Whoever writes a color in one model and looks at the others has the same color and the same numbers after it.</summary>
    [TestMethod]
    public void AnotherModel_ChangesNothing()
    {
        var (color, random, commits) = (new State<Color>(s_accent), new Random(3), 0);
        using var app = Show(new ColorPanel(color).OnValueCommitted(_ => commits++));
        var models = Enum.GetValues<ColorModel>();
        for (var i = 0; i < 60; i++)
        {
            var model = models[i % 4];
            app.Run(() => Panel(app).Model = model);
            for (var part = 0; part < 4; part++)
            {
                var number = Panel(app).Rows!.Numbers[part];
                var value = Math.Round(random.NextDouble() * number.Maximum, model == ColorModel.Oklch && part < 2 ? 3 : 0);
                app.Run(() => number.Value = value);
            }

            var (point, before) = (Panel(app).Point, color.Value);
            commits = 0;
            for (var j = 0; j < 6; j++)
            {
                app.Run(() => Panel(app).Model = models[random.Next(4)]);
            }

            app.Run(() => Panel(app).Model = model);
            Assert.AreEqual((point, before, 0), (Panel(app).Point, color.Value, commits), $"{i}");
        }
    }

    [TestMethod]
    [DataRow(ColorModel.Hsl, "Lightness", 0)]
    [DataRow(ColorModel.Hsl, "Lightness", 100)]
    [DataRow(ColorModel.Hsl, "Saturation", 0)]
    [DataRow(ColorModel.Hsv, "Brightness", 0)]
    [DataRow(ColorModel.Hsv, "Saturation", 0)]
    [DataRow(ColorModel.Oklch, "Lightness", 0)]
    [DataRow(ColorModel.Oklch, "Chroma", 0)]
    public void TheHueStays_ForGrayBlackAndWhite(ColorModel model, string part, int value)
    {
        var color = new State<Color>(s_accent);
        using var app = Show(new ColorPanel(color) { Model = model });
        var hue = Panel(app).Point.Hue;
        app.Find(Role.Slider, part).Fill($"{value}");
        var (red, green, blue, _) = (ColorRgba8)color.Value;
        Assert.AreEqual((red, red), (green, blue));
        foreach (var other in Enum.GetValues<ColorModel>())
        {
            app.Run(() => Panel(app).Model = other);
        }

        app.Run(() => Panel(app).Model = model);
        Assert.AreEqual(hue, Panel(app).Point.Hue, 1e-9);

        // In RGB no number has the hue, and the strip still knows it.
        app.Run(() => Panel(app).Model = ColorModel.Rgb);
        Assert.AreEqual(204, Panel(app).HueStrip.Value, model == ColorModel.Oklch ? 12 : .5);
    }

    [TestMethod]
    public void TheStrip_ChangesTheHueOfAGray()
    {
        var (color, commits) = (new State<Color>(Color.FromSrgb(128, 128, 128)), 0);
        using var app = Show(new ColorPanel(color).OnValueCommitted(_ => commits++));
        app.Find(Role.Slider, "Hue strip").Fill("120");
        Assert.AreEqual("#808080", Hex(color));
        app.Find(Role.Slider, "Saturation and brightness").Fill("100");
        Assert.AreEqual("#008000", Hex(color));
    }

    [TestMethod]
    public void KeysAlone_WriteTheNumbers()
    {
        var (color, commits) = (new State<Color>(Color.FromSrgb(0, 0, 0)), 0);
        using var app = Show(new ColorPanel(color).OnValueCommitted(_ => commits++));
        app.Find(Role.NumberBox, "Red").Focus();
        foreach (var number in (ReadOnlySpan<string>)["75", "182", "255", "50"])
        {
            app.PressKey(Key.A, KeyModifiers.Control);
            app.Type(number);
            app.PressKey(Key.Tab);
        }

        Assert.AreEqual(("#4BB6FF80", 4), (Hex(color), commits));
        app.Find(Role.NumberBox, "Red").Focus();
        app.PressKey(Key.Up);
        Assert.AreEqual("#4CB6FF80", Hex(color));
    }

    [TestMethod]
    public void TheApp_ChoosesTheModels()
    {
        var model = new State<ColorModel>(ColorModel.Oklch);
        using var app = Show(new ColorPanel { Value = s_accent, Models = [ColorModel.Hsv, ColorModel.Rgb] }.Model(model));

        // The first one stands for one that is not offered, and the value of the app stays.
        Assert.AreEqual((ColorModel.Hsv, ColorModel.Oklch), (Panel(app).ShownModel, model.Value));
        Assert.HasCount(2, app.FindAll(Role.RadioButton));
        app.Find(Role.RadioButton, "RGB").Click();
        Assert.AreEqual(ColorModel.Rgb, model.Value);
        Assert.IsNotNull(app.Find(Role.NumberBox, "Red"));
        app.Run(() => model.Value = ColorModel.Hsv);
        Assert.IsNotNull(app.Find(Role.NumberBox, "Brightness"));
        app.Run(() => Panel(app).Models = [ColorModel.Oklch]);
        Assert.IsEmpty(app.FindAll(Role.RadioButton));
        Assert.IsNotNull(app.Find(Role.NumberBox, "Chroma"));
    }

    [TestMethod]
    public void TheLabel_ChangesTheForm()
    {
        using var app = Show(new ColorPanel { Value = s_accent });
        app.Find(Role.Button, "Hex").Click();
        Assert.AreEqual((ColorTextFormat.Model, "rgb(75 182 255)"), (Panel(app).TextFormat, app.Find(Role.TextBox, "Color").Node.Value));
        app.Find(Role.Button, "RGB").Click();
        Assert.AreEqual("#4BB6FF", app.Find(Role.TextBox, "Color").Node.Value);
    }

    [TestMethod]
    public void TheColorFromBefore_ComesBack()
    {
        // It is one that no 8 bits can say, and it comes back as it was.
        var wide = Color.FromDisplayP3(0, 1, 0);
        var (color, commits) = (new State<Color>(wide), 0);
        using var app = Show(new ColorPicker(color).OnValueCommitted(_ => commits++));
        var picker = app.Find<ColorPicker>().Visual;
        app.Run(picker.Open);
        app.Find(Role.TextBox, "Color").Fill("red");
        Assert.AreEqual((s_red, wide, 1), (color.Value, Panel(app).Before, commits));
        app.Find<ColorSwatch>().Click();
        Assert.AreEqual((wide, 2), (color.Value, commits));

        // The next time it is the color of then.
        app.Find(Role.TextBox, "Color").Fill("red");
        app.PressKey(Key.Escape);
        app.Run(picker.Open);
        Assert.AreEqual(s_red, Panel(app).Before);
    }

    [TestMethod]
    public void Swatches_AreReachedWithTheArrows()
    {
        var (color, commits, swatches) = (new State<Color>(s_accent), 0, new BindableList<Color> { s_accent, s_red, s_red });
        using var app = Show(new ColorPanel(color) { Swatches = swatches }.OnValueCommitted(_ => commits++));
        var all = app.FindAll<ColorSwatch>();
        Assert.AreEqual((4, true, false), (all.Count, all[1].Visual.IsChosen, all[2].Visual.IsChosen));
        all[1].Focus();
        app.PressKey(Key.Right);
        app.PressKey(Key.Space);
        Assert.AreEqual((s_red, 1), (color.Value, commits));
        app.Run(() => swatches.Add(Color.FromSrgb(0, 255, 0)));
        app.PressKey(Key.End);
        app.PressKey(Key.Enter);
        Assert.AreEqual("#00FF00", Hex(color));
        app.Run(swatches.Clear);
        Assert.HasCount(1, app.FindAll<ColorSwatch>());
    }

    /// <summary>A window of its own is not there in each system, so the panel has to fit into this one, or scroll in it.</summary>
    [TestMethod]
    [DataRow(420, 900, 1)]
    [DataRow(420, 900, 2)]
    [DataRow(420, 300, 1)]
    [DataRow(420, 300, 2)]
    public void ASmallWindow_HasAllOfThePanel(int width, int height, int textScale)
    {
        foreach (var density in Enum.GetValues<Density>())
        {
            foreach (var direction in Enum.GetValues<FlowDirection>())
            {
                foreach (var model in Enum.GetValues<ColorModel>())
                {
                    var how = string.Create(CultureInfo.InvariantCulture, $"{density}, {direction}, {model}");
                    using var app = new TestApplication(
                        () => new Window("Test") { Content = new ColorPicker { Value = s_accent, Model = model, Swatches = [s_accent, s_red] }, Width = width, Height = height, FlowDirection = direction },
                        new TestOptions { Features = PlatformFeatures.None });
                    app.Window.Use(Theme.Nocturne with { Density = density, TextScale = textScale });
                    app.Turn();
                    app.Run(app.Find<ColorPicker>().Visual.Open);
                    app.FinishMotion();
                    var panel = app.Find<ColorPanel>();
                    Assert.IsGreaterThanOrEqualTo(0, panel.Bounds.Left, how);
                    Assert.IsLessThanOrEqualTo(width, panel.Bounds.Right, how);
                    foreach (var child in panel.Visual.Children)
                    {
                        Assert.IsLessThanOrEqualTo(panel.Visual.Size.Width + .01, child.Position.X + child.Size.Width, $"{how}: {child}");
                        Assert.IsGreaterThanOrEqualTo(-.01, child.Position.X, $"{how}: {child}");
                    }

                    // The last one comes into sight with the keyboard.
                    var last = app.FindAll<ColorSwatch>()[^1];
                    last.Focus();
                    app.FinishMotion();
                    Assert.IsLessThanOrEqualTo(height, last.Bounds.Bottom, how);
                    Assert.IsGreaterThanOrEqualTo(0, last.Bounds.Top, how);
                }
            }
        }
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Content = content, Height = 900 });

    private static ColorPanel Panel(TestApplication app) => app.Find<ColorPanel>().Visual;

    private static string Hex(State<Color> color) => Hex(color.Value);

    private static string Hex(Color color)
    {
        Span<char> text = stackalloc char[ColorText.HexLength];
        return new string(text[..ColorText.Write((ColorRgba8)color, text)]);
    }

    private static void Press(TestApplication app, PointF64 place)
    {
        app.MovePointer(place);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left });
    }

    private static void Release(TestApplication app, PointF64 place)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left });

    private static void FocusPart(TestApplication app, string part)
    {
        var panel = Panel(app);
        Visual visual = part switch
        {
            "Field" => panel.Field,
            "Format" => panel.FormatPart,
            "Area" => panel.Area,
            "Strip" => panel.HueStrip,
            "Before" => panel.BeforePart,
            "Models" => panel.ModelsPart,
            "Fader" => panel.Rows!.Faders[1],
            "Number" => panel.Rows!.Numbers[0],
            _ => app.FindAll<ColorSwatch>()[^1].Visual,
        };
        app.Run(() => visual.FocusFirst());
        Assert.IsNotNull(app.Window.FocusedVisual, part);
    }
}
