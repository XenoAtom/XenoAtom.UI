// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What a <see cref="ColorPanel"/> does when an app corrects or refuses a color, when somebody takes a change back, and with colors that eight bits cannot say.</summary>
[TestClass]
public sealed class ColorPanelEdgeTests
{
    private static readonly Color s_blue = Color.FromSrgb(0, 0, 255);
    private static readonly Color s_red = Color.FromSrgb(255, 0, 0);
    private static readonly Color s_green = Color.FromSrgb(0, 128, 0);
    private static readonly Color s_wide = Color.FromDisplayP3(0, 1, 0);

    [TestMethod]
    public void ANumberOfAFunction_CannotBeChanged()
    {
        var color = new State<Color>(s_blue);
        using var app = Show(new ColorPanel().Value(() => color.Value));
        app.Run(() => Panel(app).Rows!.Numbers[0].Focus());
        app.PressKey(Key.Up);
        app.PressKey(Key.Delete);
        app.PressKey(Key.Enter);
        Assert.AreEqual(s_blue, Panel(app).Value);
        Assert.AreEqual(SemanticActions.None, app.Find(Role.NumberBox, "Red").Node.Actions & (SemanticActions.Increase | SemanticActions.SetValue));
    }

    /// <summary>The fader stays where it was, and the color is another one all the same.</summary>
    [TestMethod]
    [DataRow("Fader")]
    [DataRow("Strip")]
    [DataRow("Area")]
    [DataRow("Number")]
    public void AColorThatTheAppCorrects_IsCommittedOnce(string part)
    {
        var (color, commits) = (new State<Color>(s_blue), 0);
        using var app = Show(new ColorPanel(new Binding<Color>(color, new Answering(_ => s_green))).OnValueCommitted(_ => commits++));
        FocusPart(app, part);
        app.PressKey(part == "Area" ? Key.Left : Key.Up);
        app.PressKey(Key.Tab);
        Assert.AreEqual((s_green, 1), (color.Value, commits));
    }

    /// <summary>The color of the app is another one than the one of now, which came from a swatch.</summary>
    [TestMethod]
    [DataRow("Fader")]
    [DataRow("Strip")]
    [DataRow("Area")]
    [DataRow("Number")]
    public void Escape_BringsBackAColorThatNoTextSays(string part)
    {
        var (color, commits) = (new State<Color>(s_blue), 0);
        using var app = Show(new ColorPanel(color) { Swatches = [s_wide] }.OnValueCommitted(_ => commits++));
        app.FindAll<ColorSwatch>()[^1].Click();
        Assert.AreEqual((s_wide, 1), (color.Value, commits));
        DragAndTakeBack(app, part, color);
        Assert.AreEqual((s_wide, 1), (color.Value, commits));
    }

    /// <summary>The place in OKLCH is one that no screen shows, and it comes back too.</summary>
    [TestMethod]
    [DataRow("Fader")]
    [DataRow("Strip")]
    [DataRow("Area")]
    [DataRow("Number")]
    public void Escape_BringsBackAPlaceThatNoScreenShows(string part)
    {
        var color = new State<Color>(s_blue);
        using var app = Show(new ColorPanel(color));
        app.Find(Role.TextBox, "Color").Fill("oklch(0.7 0.4 150)");
        var before = color.Value;
        DragAndTakeBack(app, part, color);
        Assert.AreEqual(before, color.Value);
        app.Run(() => Panel(app).Model = ColorModel.Oklch);
        Assert.AreEqual((.7, .4, 150d), (Panel(app).Point.First, Panel(app).Point.Second, Panel(app).Point.Third));
    }

    /// <summary>The change was taken back, so nobody hears of it later.</summary>
    [TestMethod]
    [DataRow("Fader")]
    [DataRow("Strip")]
    [DataRow("Area")]
    [DataRow("Number")]
    public void AfterEscape_ARefusedChangeIsNotCommitted(string part)
    {
        var (color, commits, refuses) = (new State<Color>(Color.FromSrgb(200, 90, 40)), 0, false);
        using var app = Show(new ColorPanel(new Binding<Color>(color, new Answering(value => refuses ? color.Value : value))).OnValueCommitted(_ => commits++));
        DragAndTakeBack(app, part, color);
        refuses = true;
        var before = color.Value;
        foreach (var other in (ReadOnlySpan<string>)["Area", "Fader", "Strip", "Number"])
        {
            FocusPart(app, other);
            app.PressKey(other == "Area" ? Key.Left : Key.Up);
        }

        app.PressKey(Key.Tab);
        Assert.AreEqual((before, 0), (color.Value, commits));
    }

    /// <summary>Half of the way is no whole step of eight bits.</summary>
    [TestMethod]
    [DataRow("Text")]
    [DataRow("Swatch")]
    [DataRow("Fader")]
    [DataRow("Area")]
    [DataRow("Pipette")]
    public void WithoutAlpha_TheOneOfTheAppStaysExactly(string part)
    {
        var color = new State<Color>(s_blue.WithAlpha(.5f));
        using var app = Show(new ColorPanel(color) { HasAlpha = false, Swatches = [s_red] });
        switch (part)
        {
            case "Text":
                app.Find(Role.TextBox, "Color").Fill("#FF00007F");
                break;
            case "Swatch":
                app.FindAll<ColorSwatch>()[^1].Click();
                break;
            case "Pipette":
                app.Find(Role.Button, "Pick a color from the screen").Click();
                app.System.ColorSampler.Answer(s_red);
                break;
            default:
                FocusPart(app, part);
                app.PressKey(part == "Area" ? Key.Left : Key.Up);
                break;
        }

        Assert.AreNotEqual(s_blue.WithAlpha(.5f), color.Value);
        Assert.AreEqual(.5f, color.Value.A);
    }

    [TestMethod]
    public void UndoWithoutAlpha_KeepsTheOneOfNow()
    {
        var color = new State<Color>(s_blue);
        using var app = Show(new ColorPanel(color));
        app.Run(() => Panel(app).Field.Focus());
        app.PressKey(Key.A, KeyModifiers.Control);
        app.System.Clipboard.Text = "#FF000040";
        app.PressKey(Key.V, KeyModifiers.Control);
        var alpha = color.Value.A;
        Assert.AreEqual(.25f, alpha, .01f);
        app.Run(() => Panel(app).HasAlpha = false);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(s_blue.WithAlpha(alpha), color.Value);
    }

    /// <summary>It has the same eight bits as the color of the app, and is another color.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AColorThatSomebodyTakes_IsTheOneThatComes(bool isPipette)
    {
        var fitted = (Color)(ColorRgba8)s_wide.FitTo(ColorSpace.EncodedSrgb);
        var color = new State<Color>(s_wide);
        using var app = Show(new ColorPanel(color) { Swatches = [fitted] });
        app.Find(Role.TextBox, "Color").Fill("red");
        if (isPipette)
        {
            app.Find(Role.Button, "Pick a color from the screen").Click();
            app.System.ColorSampler.Answer(fitted);
        }
        else
        {
            app.FindAll<ColorSwatch>()[^1].Click();
        }

        Assert.AreEqual(fitted, color.Value);
    }

    /// <summary>The two circles of hues are not the same, so going from one to the other and back must not count.</summary>
    [TestMethod]
    public void AGray_KeepsTheHueOfEachModel()
    {
        var color = new State<Color>(Color.FromSrgb(128, 128, 128));
        using var app = Show(new ColorPanel(color) { Model = ColorModel.Hsl });
        app.Find(Role.Slider, "Hue").Fill("90");
        app.Run(() => Panel(app).Model = ColorModel.Oklch);
        app.Find(Role.Slider, "Lightness").Fill("0.6");
        app.Run(() => Panel(app).Model = ColorModel.Hsl);
        Assert.AreEqual(90, Panel(app).Point.First);

        var hue = Panel(app).GetPoint(ColorModel.Oklch).Third;
        app.Find(Role.Slider, "Lightness").Fill("20");
        Assert.AreEqual(hue, Panel(app).GetPoint(ColorModel.Oklch).Third);
    }

    [TestMethod]
    public void TheHueOfAGray_IsCommittedFromItsNumber()
    {
        var (color, commits) = (new State<Color>(Color.FromSrgb(128, 128, 128)), 0);
        using var app = Show(new ColorPanel(color) { Model = ColorModel.Hsl }.OnValueCommitted(_ => commits++));
        FocusPart(app, "Number");
        app.PressKey(Key.Up);
        Assert.AreEqual((1d, 1), (Panel(app).Point.First, commits));
    }

    [TestMethod]
    [DataRow("hsv(135 23% 3.3334%)", ColorModel.Hsv)]
    [DataRow("hsl(135 23% 3.33334%)", ColorModel.Hsl)]
    [DataRow("hsv(135 23% 3.3333334%)", ColorModel.Hsv)]
    [DataRow("oklch(0.123456 0.0123456 150.12345 / 50%)", ColorModel.Oklch)]
    public void TheTextOfAColor_SaysThisColor(string text, ColorModel model)
    {
        Assert.IsTrue(ColorText.TryRead(text, out var point));
        Assert.AreEqual(model, point.Model);
        Span<char> written = stackalloc char[ColorText.MaxLength];
        written = written[..ColorText.WriteModel(point, written)];
        Assert.IsTrue(ColorText.TryRead(written, out var read), written.ToString());
        Assert.AreEqual(point.Rgba, read.Rgba, written.ToString());
    }

    /// <summary>The longest text has its room: many digits in each part, and an alpha.</summary>
    [TestMethod]
    public void EachText_HasRoom()
    {
        var random = new Random(5);
        Span<char> written = stackalloc char[ColorText.MaxLength];
        for (var i = 0; i < 20_000; i++)
        {
            var model = (ColorModel)random.Next(4);
            var point = model switch
            {
                ColorModel.Rgb => ColorPoint.At(model, random.Next(256), random.Next(256), random.Next(256), random.NextDouble() * 100),
                ColorModel.Oklch => ColorPoint.At(model, random.NextDouble(), random.NextDouble() * .4, random.NextDouble() * 360, random.NextDouble() * 100),
                _ => ColorPoint.At(model, random.NextDouble() * 360, random.NextDouble() * 100, random.NextDouble() * 100, random.NextDouble() * 100),
            };
            var text = written[..ColorText.WriteModel(point, written)];
            Assert.IsTrue(ColorText.TryRead(text, out var read), text.ToString());
            Assert.AreEqual(point.Rgba, read.Rgba, text.ToString());
        }
    }

    /// <summary>The text around the caret is a string of its own for a system whose input method asks for it.</summary>
    [TestMethod]
    [DoNotParallelize]
    [DataRow(ColorModel.Rgb)]
    [DataRow(ColorModel.Oklch)]
    public void ADragOfANumber_AllocatesNothing(ColorModel model)
    {
        var color = new State<Color>(Color.FromSrgb(100, 90, 80));
        using var app = new TestApplication(
            () => new Window("Test") { Content = new ColorPicker(color) { Name = "Accent", Model = model }, Height = 900 },
            new TestOptions { Features = new TestOptions().Features & ~PlatformFeatures.TextAroundCaret });
        app.Run(app.Find<ColorPicker>().Visual.Open);
        var center = app.Find(Role.NumberBox, model == ColorModel.Rgb ? "Red" : "Lightness").Bounds.Center;
        Press(app, center);
        for (var i = 0; i < 40; i++)
        {
            app.MovePointer(center + new SizeF64(20 + (i % 2 * 20), 0));
        }

        Assert.AreEqual(0, app.Allocations(() =>
        {
            for (var i = 0; i < 20; i++)
            {
                app.MovePointer(center + new SizeF64(20 + (i % 2 * 20), 0));
            }
        }));
    }

    /// <summary>The desktop can answer late, or never, whether it has a pipette.</summary>
    [TestMethod]
    public void APanelThatIsGone_IsNotHeldByTheQuestionForThePipette()
    {
        using var app = TestApplication.Show(new TextBlock("Empty"));
        app.System.ColorSampler.Availability = new TaskCompletionSource<bool>();
        app.ExpectCollected(ShowThenRemove(app));
    }

    [TestMethod]
    public void ALateAnswer_BringsNoButtonBack()
    {
        var answer = new TaskCompletionSource<bool>();
        var panel = new ColorPanel();
        using var app = TestApplication.Show(new TextBlock("Empty"));
        app.System.ColorSampler.Availability = answer;
        app.Run(() => app.Window.Content = panel);
        app.Run(() => app.Window.Content = new TextBlock("Empty"));
        app.System.ColorSampler.Availability = null;
        app.System.ColorSampler.IsThere = false;
        app.Run(() => app.Window.Content = panel);
        app.Run(() => answer.SetResult(true));
        Assert.IsFalse(panel.HasPipette);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ShowThenRemove(TestApplication app)
    {
        var panel = new ColorPanel();
        app.Run(() => app.Window.Content = panel);
        app.Run(() => app.Window.Content = new TextBlock("Empty"));
        app.FinishMotion();
        return new WeakReference(panel);
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Content = content, Height = 900 });

    private static ColorPanel Panel(TestApplication app) => app.Find<ColorPanel>().Visual;

    private static Visual GetPart(TestApplication app, string part) => part switch
    {
        "Area" => Panel(app).Area,
        "Strip" => Panel(app).HueStrip,
        "Fader" => Panel(app).Rows!.Faders[0],
        _ => Panel(app).Rows!.Numbers[0],
    };

    private static void FocusPart(TestApplication app, string part) => app.Run(() => GetPart(app, part).Focus());

    /// <summary>Drags a part to another color, and presses Escape before the hand is up.</summary>
    private static void DragAndTakeBack(TestApplication app, string part, State<Color> color)
    {
        // Only the press that brings the keyboard can drag a number.
        app.Run(() => Panel(app).Field.Focus());
        var before = color.Value;
        var bounds = app.FindAll<Visual>().First(node => ReferenceEquals(node.Visual, GetPart(app, part))).Bounds;
        var place = bounds.Center;
        Press(app, place);
        for (var i = 1; i <= 10; i++)
        {
            place = bounds.Center + new SizeF64(i * 4, part is "Area" or "Strip" ? i * 4 : 0);
            app.MovePointer(place);
        }

        Assert.AreNotEqual(before, color.Value, part);
        app.PressKey(Key.Escape);
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left });
    }

    private static void Press(TestApplication app, PointF64 place)
    {
        app.MovePointer(place);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left });
    }

    /// <summary>An app that makes another color of the one that somebody chooses.</summary>
    private sealed class Answering(Func<Color, Color> answer) : BindingAccessor<Color>("Value", isReadOnly: false, isCorrected: true)
    {
        /// <inheritdoc/>
        public override Color GetValue(object owner) => ((State<Color>)owner).Value;

        /// <inheritdoc/>
        public override void SetValue(object owner, Color value) => ((State<Color>)owner).Value = answer(value);
    }
}
