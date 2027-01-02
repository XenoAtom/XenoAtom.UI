// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using Gallery.Pages;
using Gallery.Shell;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Tools;

namespace XenoAtom.UI.Tests;

/// <summary>The pages of <c>samples/Gallery</c>. The pictures are made from the same data as the window, so no control has a page without a test.</summary>
[TestClass]
public sealed class GalleryTests
{
    /// <summary>The window draws its title, as on each desktop.</summary>
    internal static readonly TestOptions WithTitle = new() { Features = TestPlatform.AllFeatures | PlatformFeatures.WindowParts };

    /// <summary>The photos of a page are there before the test looks at it.</summary>
    internal static readonly TestOptions WithPhotos = new() { WaitsForImages = true };

    /// <summary>For actions at random, which have motion.</summary>
    internal static readonly TestOptions Exploring = WithPhotos with { HasMotion = true };

    // The colors fade from one look to the other, and a picture is made at the end.
    private static readonly TestOptions s_light = new() { SystemSettings = new() { IsDark = false } };

    // The pictures of the list and of the overview have these pages, so a new control does not change them.
    private static readonly GalleryPage[] s_pages = Array.ConvertAll(
        ["Overview", "Looks", "Colors", "Text", "Icons", "Motion", "Button", "Command", "Menu", "Check box", "Text box", "Number box", "Password box", "Tooltip", "Popup", "Dialog", "Toast"],
        static (string name) => PageList.Find(name)!);

    public static IEnumerable<object[]> Pages => PageList.All.Select(static page => new object[] { page.Name });

    // The size of a panel is the sum of its rounded parts, so the contract is only for controls.
    public static IEnumerable<object[]> Stages => PageList.All.Where(static page => page.Stage?.Invoke().Control is Control).Select(static page => new object[] { page.Name });

    /// <summary>Each control in three themes, three densities, both directions, both skins and with larger texts. The first pages are large, and have only the themes.</summary>
    [TestMethod]
    [DynamicData(nameof(Pages))]
    public void Page_LooksRight(string name)
    {
        var page = PageList.Find(name)!;
        using var app = new TestApplication(() =>
        {
            var window = new Window("Sheet") { SizeToContent = true, Background = ThemeColor.Chassis };
            var shelf = new Shelf(s_pages, new GalleryLook(Application.Current, window, new GalleryOptions { Theme = ThemeChoice.Nocturne }), static _ => { });
            var tiles = new Grid { ColumnSpacing = 3, RowSpacing = 3, Padding = new InsetsF64(3) }
                .Cell(0, 0, Tile(Theme.Nocturne))
                .Cell(0, 1, Tile(Theme.Aubade))
                .Cell(0, 2, Tile(Theme.Marcato));
            window.Content = page.Group == "Base" ? tiles : tiles
                .Cell(1, 0, Tile(Theme.Nocturne with { Density = Density.Compact }))
                .Cell(1, 1, Tile(Theme.Aubade with { Density = Density.Touch }))
                .Cell(1, 2, Tile(Theme.Aubade with { TextScale = 1.5 }))
                .Cell(2, 0, Tile(Theme.Nocturne).Use(new DraftSkin()))
                .Cell(2, 1, Tile(Theme.Aubade).Use(new DraftSkin()))
                .Cell(2, 2, Tile(Theme.Aubade).FlowDirection(FlowDirection.RightToLeft));
            return window;

            Visual Tile(Theme theme) => new Plate(CreateContent(page, shelf)) { Width = 430 }.Use(theme);
        });
        app.FinishMotion();
        if (name is "Image" or "Tiles" or "Drag and drop" or "Windows")
        {
            app.WaitForImages();
        }

        if (name is "Progress bar" or "Spinner")
        {
            // When the clock begins, the piece of a bar that waits has not come in yet, and a spinner waits its moment.
            app.Advance(TimeSpan.FromMilliseconds(700));
        }

        app.Capture(new CaptureOptions { ShowSecrets = true }).Verify(name.Replace(" ", "", StringComparison.Ordinal));
    }

    [TestMethod]
    [DynamicData(nameof(Stages))]
    public void Control_KeepsTheContract(string name) => ControlContract.Verify(() => PageList.Find(name)!.Stage!().Control, name switch
    {
        // SelectionListTests looks at the memory of a press without the line for all.
        "Selection list" => new ContractOptions().Skip(ContractCheck.Allocations, "A press changes the count in the line for all, which is a new text."),
        "Tiles" or "Drag and drop" => new ContractOptions { Application = WithPhotos },
        "Code editor" => new ContractOptions { WritesTab = true },
        _ => new ContractOptions(),
    });

    /// <summary>The variable <c>XAUI_RANDOM</c> makes the run longer: it has the actions for each page.</summary>
    [TestMethod]
    [DynamicData(nameof(Pages))]
    public void Page_CanBeUsedAtRandom(string name)
    {
        const int ActionsPerLife = 200;
        var (actions, first) = Environment.GetEnvironmentVariable("XAUI_RANDOM") is null ? (40, 0) : RandomTests.Settings;
        for (var (life, left) = (first * 10_000, actions); left > 0; life++, left -= ActionsPerLife)
        {
            TestApplication.Explore(() => MainWindow.Create(new GalleryOptions { Page = name }), seed: name.Length + life, actions: Math.Min(left, ActionsPerLife), options: Exploring);
        }
    }

    [TestMethod]
    [DataRow("Dark", "")]
    [DataRow("Light", "Button --theme Aubade --accent Violet --density Compact")]
    [DataRow("Contrast", "Looks --theme Marcato --right-to-left")]
    [DataRow("Large", "TextBox --text-size 150 --skin Draft")]
    public void Window_LooksRight(string name, string args)
    {
        Assert.IsTrue(GalleryOptions.TryParse(args.Split(' ', StringSplitOptions.RemoveEmptyEntries), out var options, out var error), error);
        using var app = new TestApplication(() => MainWindow.Create(options, s_pages), WithTitle);
        app.Activate();
        app.FinishMotion();
        app.Capture().Verify(name);
    }

    /// <summary>A page tells the values of a property in words. What C# writes for them belongs into the code of the sample.</summary>
    [TestMethod]
    [DynamicData(nameof(Stages))]
    public void Values_AreWords(string name)
    {
        string[] code = ["null", "NaN", "true", "false", "True", "False", "-1"];
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = name }));
        Visit(FindBody(app));
        foreach (var field in app.FindAll(Role.TextBox))
        {
            CollectionAssert.DoesNotContain(code, field.Value, field.Name);
        }

        void Visit(Visual visual)
        {
            if (visual is TextBlock { Text: { } text })
            {
                CollectionAssert.DoesNotContain(code, text);
            }

            foreach (var child in visual.Children)
            {
                Visit(child);
            }
        }
    }

    [TestMethod]
    public void CodeEditor_CanSwitchPalettesWithoutReplacingTheText()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "Code editor" }));
        var editor = app.Find<CodeEditor>(static editor => editor.Name == "Code").Visual;
        var text = editor.Document;
        foreach (var choice in new[] { "Tint", "Dark+", "Light+", "Fast" })
        {
            app.Find(Role.RadioButton, choice).Select();
            app.WaitUntil(() => editor.Colors.IsDone);
            Assert.AreSame(text, editor.Document);
            Assert.AreEqual(choice == "Fast", editor.Colorizer!.IsQuick);
            Assert.AreEqual(choice is "Dark+" or "Light+", editor.Lines.Shown.ToArray().Any(line => line.Colors.Spans.Any(span => !span.Color.IsInherited)));
        }
    }

    [TestMethod]
    public void EachPage_FillsTheRoomBesideTheList()
    {
        foreach (var page in PageList.All)
        {
            // Without the panel at the right, the room for the page begins behind the list and ends with the window.
            using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = page.Name }));
            app.Find(Role.ToggleButton, "Look").Press();
            foreach (var width in new[] { 700, 1500, 2200, 2800, 1200 })
            {
                app.Resize(new SizeF64(width, 1000));
                app.FinishMotion();
                var body = FindBody(app);
                Assert.IsLessThan(20, width - (body.GetPositionInWindow().X + body.Size.Width), $"{page.Name} in a window with {width} units");
            }
        }
    }

    [TestMethod]
    public void SearchBox_ShowsWhatItFinds()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "Search box" }));
        var search = app.Find(Role.SearchBox, "Search");
        var cities = app.Find(Role.List, "Cities");
        search.Fill("york");
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsTrue(cities.Exists(Role.ListItem, "New York"));
        Assert.IsFalse(cities.Exists(Role.ListItem, "Oslo"));
        search.Fill("hello");
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsTrue(app.Exists(Role.Text, "No city has this in its name"));
    }

    /// <summary>Opens a page as somebody does who knows its name.</summary>
    internal static void OpenPage(TestApplication app, string page)
    {
        app.Find(Role.List, "Pages").Focus();
        app.Type(page);
        app.FinishMotion();
        app.Advance(TimeSpan.FromSeconds(3));
        Assert.IsTrue(app.Find(Role.ListItem, page).IsSelected);
    }

    /// <summary>Finds what scrolls the page.</summary>
    internal static ScrollViewer FindBody(TestApplication app)
    {
        return Find(app.Window.Content!)!;

        static ScrollViewer? Find(Visual visual)
        {
            if (visual is ScrollViewer { Content: ComputedVisual } body)
            {
                return body;
            }

            foreach (var child in visual.Children)
            {
                if (Find(child) is { } found)
                {
                    return found;
                }
            }

            return null;
        }
    }

    [TestMethod]
    public void EachControl_HasAPage()
    {
        // What stands for a type of its own on another page, or is only a part of one.
        HashSet<string> others = [nameof(ScrollBar), nameof(CalendarDay), nameof(ChartTable), nameof(FloatPlate), nameof(MenuItem), nameof(CommandRow), nameof(CompletionRow), nameof(NavigationRow), nameof(ComboRow), nameof(MenuSeparator), nameof(PropertyReset), nameof(PropertyRow), nameof(SelectItem), nameof(TreeWaitingRow), nameof(WaitingRow)];
        var shown = new HashSet<string>(others);
        foreach (var page in PageList.All)
        {
            using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = page.Name }));
            Visit(app.Window.Content!);
        }

        var missing = typeof(Control).Assembly.GetExportedTypes().Where(static type => type.IsSubclassOf(typeof(Control)) && !type.IsAbstract).Select(static type => type.Name).Except(shown).ToArray();
        Assert.IsEmpty(missing, $"No page shows {string.Join(", ", missing)}.");

        void Visit(Visual visual)
        {
            shown.Add(visual.GetType().Name);
            foreach (var child in visual.Children)
            {
                Visit(child);
            }
        }
    }

    [TestMethod]
    public void TheTimesOfMotion_ChangeWhileTheAppRuns()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "Motion" }), s_light);
        var times = app.Find(Role.Button, "Times");
        Assert.IsFalse(app.Exists(Role.ComboBox, "Opens"), "They are closed at the start.");
        Assert.IsNull(times.Value);
        times.Click();
        app.Find(Role.ComboBox, "Opens").ScrollIntoView();
        app.Find(Role.ComboBox, "Opens").Click();
        app.Find(Role.ListItem, "At once").Click();
        app.Find(Role.RadioButton, "200 %").Click();
        Assert.AreEqual(MotionSettings.Default with { Open = Motion.None, Speed = 2 }, app.Application.Motions);
        Assert.AreEqual("1 changed", times.Value, "So nobody wonders why something is slow while they are closed.");
        app.Find(Role.Button, "All at once").Click();
        Assert.AreEqual(MotionSettings.None with { Speed = 2 }, app.Application.Motions);
        Assert.AreEqual("7 changed", times.Value, "The wheel has no time in both.");
        app.Find(Role.Button, "Reset").Click();
        Assert.IsNull(times.Value);
        Assert.AreEqual(MotionSettings.Default with { Speed = 2 }, app.Application.Motions);
    }

    [TestMethod]
    public void TheLook_ChangesTheWholeApp()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions()), s_light);
        Assert.AreEqual(Theme.Aubade, GetTheme());
        app.System.IsDark = true;
        Assert.AreEqual(Theme.Nocturne, GetTheme());

        app.Find(Role.ToggleButton, "Aubade").Click();
        Assert.AreEqual(Theme.Aubade, GetTheme());
        app.Find(Role.RadioButton, "Touch").Click();
        app.Find(Role.RadioButton, "50 %").Click();
        app.Find(Role.RadioButton, "150").Click();
        Assert.AreEqual(Theme.Aubade with { Density = Density.Touch, TextScale = 1.5 }, GetTheme());
        Assert.AreEqual(MotionSettings.Default with { Speed = .5 }, app.Application.Motions);

        Theme GetTheme() => app.Application.Scope.Theme;
    }

    [TestMethod]
    public void TheSkin_TheDirectionAndTheMotion_Change()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions()));
        app.Find(Role.RadioButton, "Draft").Click();
        Assert.IsTrue(IsDraft());
        app.Find(Role.RadioButton, "Less").Click();
        Assert.IsTrue(app.Application.HasReducedMotion);
        app.Find(Role.RadioButton, "Right to left").Click();
        Assert.IsTrue(app.Window.IsRightToLeft);
        app.Find(Role.RadioButton, "Timbre").Click();
        app.Find(Role.RadioButton, "System").Click();
        app.Find(Role.RadioButton, "Left to right").Click();
        Assert.IsFalse(app.Window.IsRightToLeft || app.Application.HasReducedMotion || IsDraft());

        bool IsDraft() => app.Application.Scope.GetOwnParts().Any(static part => part is DraftSkin);
    }

    /// <summary>The seven rows of the page change, and change back, while the app runs.</summary>
    [TestMethod]
    public void SevenLooks_ChangeAndComeBack()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "Looks", Theme = ThemeChoice.Nocturne }));
        var titles = new[] { "Another accent", "Another density", "The numbers of a button", "One part of a button", "The drawing of a button", "A button made of visuals", "Everything" };
        app.FinishMotion();
        var before = app.Capture();
        foreach (var title in titles)
        {
            app.Find(Role.ToggleButton, $"Use it: {title}").Click();
        }

        app.MovePointer(new PointF64(1, 1));
        app.FinishMotion();
        app.Capture(app.Find<Visual>(static visual => visual is Plate { Content: EdgeLayout, IsQuiet: false }).Bounds).Verify();
        foreach (var title in titles)
        {
            app.Find(Role.ToggleButton, $"Use it: {title}").Click();
        }

        app.MovePointer(new PointF64(1, 1));
        app.Window.Focus();
        app.FinishMotion();
        Assert.IsTrue(XenoAtom.UI.Inspection.BitmapComparison.Compare(before, app.Capture()).IsEqual);
    }

    [TestMethod]
    public void TheList_FindsAPage_AndOpensIt()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions()));
        app.PressKey(Key.F, KeyModifiers.Control);
        app.Type("toa");
        app.PressKey(Key.Enter);
        Assert.AreEqual("Toast", app.Find<TextBlock>(static text => text.Kind == TextKind.Headline).Name);
        Assert.IsFalse(app.Exists(Role.ListItem, "Password box"));
    }

    [TestMethod]
    public void AFoundPage_BeginsAtItsTop()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "Icons" }));
        var body = app.Find<ScrollViewer>(static viewer => viewer.Content is ComputedVisual).Visual;
        app.Run(() => body.Offset = new PointF64(0, 300));
        app.PressKey(Key.F, KeyModifiers.Control);
        app.Type("button");
        app.PressKey(Key.Enter);
        app.FinishMotion();
        Assert.AreEqual(default, body.Offset);
    }

    /// <summary>Beside the page, the look would leave it no room in a narrow window. The page is there again when the look has gone.</summary>
    [TestMethod]
    public void TheLook_TakesThePlaceOfThePage_InANarrowWindow()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "Button" }));
        app.Resize(new SizeF64(420, 360));
        Assert.IsTrue(app.Exists(Role.Text, "In code"));
        Assert.IsFalse(app.Exists(Role.ToggleButton, "Aubade"));

        app.Find(Role.ToggleButton, "Look").Click();
        app.FinishMotion();
        Assert.IsFalse(app.Exists(Role.Text, "In code"));
        Assert.IsGreaterThan(400, app.Find<ScrollViewer>(static viewer => viewer.IsEffectivelyVisible && viewer.Content is not ComputedVisual).Bounds.Width);

        app.Find(Role.ToggleButton, "Look").Click();
        app.FinishMotion();
        Assert.IsTrue(app.Exists(Role.Text, "In code"));
        Assert.IsFalse(app.Exists(Role.ToggleButton, "Aubade"));
    }

    /// <summary>What cannot be a size is not given to the control. The field says what works.</summary>
    [TestMethod]
    [DataRow("Text box", "Width")]
    [DataRow("Stacks", "Spacing")]
    [DataRow("Radio group", "Spacing")]
    public void ANumberThatIsNoSize_ChangesNothing(string page, string property)
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = page }));
        var box = app.Find<TextBox<double>>(box => box.Name == property).Visual;
        var before = box.Value;
        foreach (var text in new[] { "Infinity", "NaN", "-4", "100000", "x" })
        {
            app.Find(Role.TextBox, property).Fill(text);
            Assert.IsNotNull(box.Error, text);
            Assert.AreEqual(text, box.Editor.Text.ToString());
        }

        app.Find(Role.TextBox, property).Fill("40");
        Assert.AreEqual((40, null), (box.Value, box.Error));
        Assert.AreNotEqual(40, before);
    }

    [TestMethod]
    [DataRow("Text box", "Copy the code", false)]
    [DataRow("Text box", "Copy the code", true)]
    [DataRow("Icons", "Copy", false)]
    [DataRow("Icons", "Copy", true)]
    public void ACopyThatEndsAfterItsPage_SaysNothing(string page, string button, bool fails)
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = page }));
        app.System.Clipboard.IsBusy = true;
        app.Find(Role.Button, button).Click();
        OpenPage(app, "Colors");
        app.FinishMotion();
        app.System.Clipboard.Fails = fails;
        app.System.Clipboard.IsBusy = false;
        Assert.IsFalse(app.Exists<ToastPanel>());

        // On a page that is still there it says it.
        OpenPage(app, page);
        app.Find(Role.Button, button).Click();
        Assert.IsTrue(app.Exists<ToastPanel>());
    }

    [TestMethod]
    public void ALookInDraft_KeepsTheSkin()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Skin = SkinChoice.Draft }));
        var skin = GetSkin();
        app.Find(Role.RadioButton, "Touch").Click();
        Assert.AreSame(skin, GetSkin());

        DraftSkin GetSkin() => app.Application.Scope.GetOwnParts().OfType<DraftSkin>().Single();
    }

    /// <summary>A row with another accent or density keeps the theme that the person has chosen.</summary>
    [TestMethod]
    public void RowsOfThePage_KeepTheMode()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "Looks", Theme = ThemeChoice.Aubade }));
        foreach (var title in new[] { "Another accent", "Another density" })
        {
            app.Find(Role.ToggleButton, $"Use it: {title}").Click();
        }

        AssertMode(ThemeMode.Light);
        app.Find(Role.ToggleButton, "Nocturne").Click();
        AssertMode(ThemeMode.Dark);

        void AssertMode(ThemeMode mode)
        {
            var buttons = app.FindAll<Button>().Select(static node => node.Visual).Where(static button => button.Content is TextBlock { Text: "Save" }).ToArray();
            Assert.HasCount(7, buttons);
            Assert.IsTrue(Array.TrueForAll(buttons, button => button.Scope!.Theme.Mode == mode));
        }
    }

    [TestMethod]
    public void ANarrowWindow_HasTheListInAPopup()
    {
        using var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = "Button" }));
        app.Resize(new SizeF64(500, 700));
        Assert.IsFalse(app.Exists(Role.TextBox, "Find a page"));
        app.Find(Role.Button, "Button").Click();
        OpenPage(app, "Toast");
        app.PressKey(Key.Enter);
        app.FinishMotion();
        Assert.IsFalse(app.Exists(Role.List, "Pages"));
        app.Find(Role.Button, "Toast").Click();
        app.Find(Role.ListItem, "Dialog").Click();
        app.FinishMotion();
        Assert.IsFalse(app.Exists(Role.List, "Pages"));
        Assert.AreEqual("Dialog", app.Find<TextBlock>(static text => text.Kind == TextKind.Headline).Name);
        app.Find(Role.Button, "Dialog").Click();
        OpenPage(app, "Toast");
        app.PressKey(Key.Enter);
        Assert.AreEqual("Toast", app.Find<TextBlock>(static text => text.Kind == TextKind.Headline).Name);

        app.Resize(new SizeF64(1180, 780));
        app.PressKey(Key.F, KeyModifiers.Control);
        Assert.IsTrue(app.Find<TextBox>(static box => box.Name == "Find a page").IsFocused);
    }

    [TestMethod]
    [DataRow("--theme", "--theme")]
    [DataRow("Nothing", "page")]
    [DataRow("Button Slider", "Slider")]
    [DataRow("--accent Pink", "accent")]
    [DataRow("--theme Pink", "--theme")]
    [DataRow("--frame None", "--frame")]
    [DataRow("--text-size 5000", "--text-size")]
    [DataRow("--color red", "--color")]
    public void WrongOptions_AreSaid(string args, string expectedFragment)
    {
        Assert.IsFalse(GalleryOptions.TryParse(args.Split(' '), out _, out var error));
        Assert.Contains(expectedFragment, error, StringComparison.Ordinal);
    }

    [TestMethod]
    public void Options_AreRead()
    {
        Assert.IsTrue(GalleryOptions.TryParse(["textbox", "--theme", "aubade", "--accent", "green", "--speed", "50", "--motion", "less", "--no-control-motion", "--soft-scroll", "--renderer", "software", "--right-to-left"], out var options, out _));
        Assert.AreEqual(new GalleryOptions { Page = "Text box", Theme = ThemeChoice.Aubade, Accent = "Green", Speed = 50, Motion = MotionChoice.Less, MovesControls = false, HasSoftScrolling = true, Renderer = RendererKind.Software, IsRightToLeft = true }, options);
    }

    [TestMethod]
    public void CodeColors_AreInTheText()
    {
        Assert.AreEqual("return=AccentInk 1.5=CautionInk \"a \\\" b\"=OkInk // the end=InkFaint", Describe("return x1 + 1.5 + \"a \\\" b\"; // the end"));
        foreach (var code in new[] { "\"", "'", "\"\\", "//", "1.", "a", "" })
        {
            Describe(code);
        }

        static string Describe(string code) => string.Join(' ', CodeColors.Find(code).Select(span => $"{code.Substring(span.Start, span.Length)}={span.Color}"));
    }

    /// <summary>Somebody has added an icon, and has not run <c>eng/icons/generate.sh</c>.</summary>
    [TestMethod]
    public void IconList_HasAllIcons()
        => CollectionAssert.AreEqual(typeof(Icons).GetProperties().Select(static property => (property.Name, (IconData)property.GetValue(null)!)).ToArray(), IconList.All);

    internal static Visual CreateContent(GalleryPage page, Shelf shelf)
    {
        var content = new VStack { Spacing = 16, HorizontalAlignment = HorizontalAlignment.Stretch };
        if (page.Body is { } body)
        {
            content.Add(body(shelf));
        }

        if (page.Stage?.Invoke() is { } stage)
        {
            content.Add(stage.Control);
            if (stage.Below is { } below)
            {
                content.Add(below);
            }
        }

        foreach (var example in page.Examples)
        {
            // The disks of a computer have other names on Windows, so this example gets the ones of the website.
            content.Add(example.Create == DiskFolders.Create ? DiskFolders.Create("/home/ada", drives: null) : example.Create());
        }

        if (page.Body is null && page.Sample is { } sample)
        {
            content.Add(sample.Create());
        }

        return content;
    }
}
