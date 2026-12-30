// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed partial class IconTests
{
    private static readonly Dictionary<string, IconData> s_icons = typeof(Icons).GetProperties(BindingFlags.Public | BindingFlags.Static).ToDictionary(static icon => icon.Name, static icon => (IconData)icon.GetValue(null)!);

    /// <summary>Somebody has changed an icon, and has not run <c>eng/icons/generate.sh</c>.</summary>
    [TestMethod]
    public void Icons_AreThoseOfTimbre_AndOfTheFolder()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "icons");
        using var timbre = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "icon.json")));
        var expected = IconRule().Matches(timbre.RootElement.GetProperty("css").GetString()!).ToDictionary(static match => match.Groups["name"].Value, static match => Uri.UnescapeDataString(match.Groups["svg"].Value));
        Assert.HasCount(67, expected);
        foreach (var file in Directory.EnumerateFiles(folder, "*.svg"))
        {
            expected.Add(Path.GetFileNameWithoutExtension(file), File.ReadAllText(file));
        }

        foreach (var (name, svg) in expected)
        {
            var root = XDocument.Parse(svg).Root!;
            var icon = s_icons[string.Concat(name.Split('-').Select(static word => $"{char.ToUpperInvariant(word[0])}{word[1..]}"))];
            Assert.AreEqual(string.Concat(root.Elements().Select(static path => path.Attribute("d")!.Value)), icon.Path, name);
            Assert.AreEqual(double.Parse(root.Attribute("stroke-width")!.Value, CultureInfo.InvariantCulture), icon.LineWidth, name);
            Assert.AreEqual($"0 0 {icon.Grid} {icon.Grid}", root.Attribute("viewBox")!.Value, name);
            Assert.IsFalse(icon.IsFilled, name);
        }

        Assert.HasCount(expected.Count, s_icons);
    }

    [TestMethod]
    public void Icons_StayInTheirGrid()
    {
        foreach (var (name, icon) in s_icons)
        {
            // A picture of 16 pixels cuts what goes beyond.
            Assert.IsTrue(new RectF64(0, 0, icon.Grid, icon.Grid).Contains(icon.Shape.Bounds.Inflate(icon.LineWidth / 2)), $"{name} {icon.Shape.Bounds}");
        }
    }

    [TestMethod]
    public void Icons_LookLikeTimbre()
    {
        var wrap = new WrapStack { Spacing = 8, Margin = new InsetsF64(8) };
        foreach (var (_, icon) in s_icons.OrderBy(static icon => icon.Key, StringComparer.Ordinal))
        {
            wrap.Add(new Icon(icon));
        }

        using var app = new TestApplication(() => new Window("Icons") { Width = 24 * 19, Height = (24 * 11) - 8, Content = wrap }, new TestOptions { Scale = 2 });
        app.Capture().Verify();
    }

    [TestMethod]
    public void Icon_HasTheSizeForItsPlace()
    {
        var (alone, inButton, large) = (new Icon(Icons.Save), new Icon(Icons.Save), new Icon(Icons.Save) { Width = 32, Height = 32 });
        using var app = TestApplication.Show(new VStack(alone, new Button(inButton) { Name = "Save" }, large));
        Assert.AreEqual(new SizeF64(16, 16), alone.Size);
        Assert.AreEqual(new SizeF64(14, 14), inButton.Size);
        Assert.AreEqual(new SizeF64(32, 32), large.Size);
        app.Run(() => app.Window.Use(Theme.Nocturne with { TextScale = 2 }));
        app.Turn();
        Assert.AreEqual(new SizeF64(32, 32), alone.Size);
        Assert.AreEqual(new SizeF64(28, 28), inButton.Size);
    }

    [TestMethod]
    public void OnlyAnIconWithAName_IsThereForAScreenReader()
    {
        using var app = TestApplication.Show(new HStack(new Icon(Icons.Warning), new Icon(Icons.Lock) { Name = "Locked" }));
        Assert.AreEqual("Locked", app.Find(Role.Image).Node.Name);
    }

    [TestMethod]
    [DataRow(16, 1)]
    [DataRow(14, 1.25)]
    [DataRow(14, 1.5)]
    [DataRow(20, 1.75)]
    public void IconWithADirection_IsMirrored(double size, double scale)
    {
        Assert.IsTrue(Icons.ChevronRight.IsDirectional);
        Assert.IsFalse(Icons.Check.IsDirectional);

        // A 1 and a check mark look the same in each language.
        Assert.IsFalse(Icons.ListNumbered.IsDirectional || Icons.Checklist.IsDirectional);
        // The picture is the same in a mirror, to each pixel. The edge of a curve can differ by a shade.
        AssertSame(Flip(Draw(Icons.ChevronRight, FlowDirection.LeftToRight)), Draw(Icons.ChevronRight, FlowDirection.RightToLeft));
        AssertSame(Flip(Draw(Icons.Undo, FlowDirection.LeftToRight)), Draw(Icons.Undo, FlowDirection.RightToLeft));
        if (double.IsInteger(size * scale))
        {
            AssertSame(Draw(Icons.Check, FlowDirection.LeftToRight), Draw(Icons.Check, FlowDirection.RightToLeft));
        }

        static void AssertSame(Bitmap one, Bitmap other) => Assert.IsTrue(BitmapComparison.Compare(one, other, tolerance: 20).IsEqual);

        static Bitmap Flip(Bitmap bitmap)
        {
            var (width, pixels) = (bitmap.Width, bitmap.Pixels.ToArray());
            var stride = pixels.Length / bitmap.Height;
            var size = stride / width;
            for (var y = 0; y < bitmap.Height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    bitmap.Pixels.Slice((y * stride) + (x * size), size).CopyTo(pixels.AsSpan((y * stride) + ((width - 1 - x) * size)));
                }
            }

            return new Bitmap(bitmap.Size, bitmap.Format, bitmap.Alpha, pixels);
        }

        Bitmap Draw(IconData icon, FlowDirection direction)
        {
            using var app = new TestApplication(
                () => new Window("Icon") { Width = size, Height = size, MinSize = default, FlowDirection = direction, Content = new Icon(icon) { Width = size, Height = size } },
                new TestOptions { Scale = scale });
            return app.Capture();
        }
    }

    [TestMethod]
    public void OtherIcon_IsDrawn_WithoutANewLayout()
    {
        var isPlaying = new State<bool>(false);
        var icon = new Icon().Data(() => isPlaying.Value ? Icons.Pause : Icons.Play);
        using var app = TestApplication.Show(icon);
        var play = app.Capture();
        app.Run(() => isPlaying.Value = true);
        app.Turn();
        Assert.IsFalse(BitmapComparison.Compare(play, app.Capture()).IsEqual);
        app.Run(() => isPlaying.Value = false);
        app.Turn();
        Assert.IsTrue(BitmapComparison.Compare(play, app.Capture()).IsEqual);
    }

    [TestMethod]
    public void WrongData_IsRefused()
    {
        Assert.ThrowsExactly<ArgumentNullException>(static () => new IconData(null!));
        Assert.ThrowsExactly<FormatException>(static () => new IconData("M2 2 save"));
        foreach (var value in new[] { 0, -1, double.NaN, double.PositiveInfinity })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new IconData("M2 2h3") { Grid = value });
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new IconData("M2 2h3") { LineWidth = value });
        }
    }

    [TestMethod]
    public void ButtonOfACommand_ShowsItsIcon()
    {
        var command = new Command("Save", static () => { });
        var button = new Button(command);
        using var app = TestApplication.Show(new HStack(button));
        var width = button.Size.Width;
        app.Run(() => command.Icon = Icons.Save);
        app.Turn();
        Assert.AreEqual(width + 14 + 6, button.Size.Width);
        Assert.AreEqual("Save", app.Find(Role.Button).Node.Name);
        app.Run(() => command.Icon = null);
        app.Turn();
        Assert.AreEqual(width, button.Size.Width);
    }

    [TestMethod]
    public void IconOnly_IsASquareWithANameAndATooltip()
    {
        var count = 0;
        var command = new Command("Save", () => count++);
        Assert.ThrowsExactly<ArgumentException>(() => Button.IconOnly(command));
        command.Icon = Icons.Save;
        var button = Button.IconOnly(command);
        using var app = TestApplication.Show(new HStack(button));
        Assert.AreEqual(new SizeF64(28, 28), button.Size);
        app.Find(Role.Button, "Save").Click();
        Assert.AreEqual(1, count);
        Assert.AreEqual("Save", button.Input!.Tooltip!.Text);
    }

    [TestMethod]
    public void Contract_HoldsForIcons()
    {
        ControlContract.Verify(static () => new Icon(Icons.Save));
        ControlContract.Verify(static probe => new Button(new Icon(Icons.Save)) { Name = "Save" }.Click(probe.Acted));
        ControlContract.Verify(static probe => new Button(new HStack(new Icon(Icons.Save), "Save") { Spacing = 6 }).Click(probe.Acted));
    }

    [TestMethod]
    public void MenuWithIcons_AlignsItsTexts()
    {
        var save = new Command("Save", static () => { });
        var (first, second) = (new MenuItem(save), new MenuItem("Close", static () => { }));
        var button = new Button("File");
        using var app = TestApplication.Show(button);
        app.Run(() => new Menu(first, second).Open(button));
        app.Turn();
        Assert.AreEqual(8, first.Label.Position.X);
        app.Run(() => save.Icon = Icons.Save);
        app.Turn();
        Assert.AreEqual(8 + 14 + 9, second.Label.Position.X);
        app.Run(() => save.Icon = null);
        app.Run(() => second.Icon = Icons.Close);
        app.Turn();
        Assert.AreEqual(8 + 14 + 9, first.Label.Position.X);
        app.Run(() => second.Icon = null);
        app.Turn();
        Assert.AreEqual(8, first.Label.Position.X);
    }

    [TestMethod]
    public void ButtonWithAnIcon_LooksLikeTimbre()
        => StateSheet.Capture(static () => new Button(new HStack(new Icon(Icons.Folder), "Open") { Spacing = 6 }), new StateSheetOptions { Scale = 1 }).Verify();

    [TestMethod]
    public void FieldWithAnError_LooksLikeTimbre()
        => StateSheet.Capture(static () => TextBox.For<int>().Name("Port").Width(110).IsClearable(true).InvalidText("Use a number."), new StateSheetOptions
        {
            Scale = 1,
            States = [new ControlState("Wrong", static (app, node) => node.Fill("54a"))],
        }).Verify();

    [GeneratedRegex("""\.i-(?<name>[a-z0-9-]+)\{--icon:url\("data:image/svg\+xml,(?<svg>[^"]*)"\)""")]
    private static partial Regex IconRule();
}
