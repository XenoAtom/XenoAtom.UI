// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Svg;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What <c>doc/display.md</c> says of its examples. <c>XenoAtom.UI.Docs.Tests</c> compiles the page itself.</summary>
[TestClass]
public sealed class DisplayPageTests
{
    [TestMethod]
    public void Services()
    {
        var backup = new State<string>("Backup");
        var isCopying = new State<bool>(false);
        var progress = new State<double>(.4);

        var services = new Plate(new VStack(
            new Group("Services", new VStack(
                new Lamp("Database", LampState.Ok),
                new Lamp().Text(() => backup.Value).State(() => isCopying.Value ? LampState.Busy : LampState.Off)) { Spacing = 8 }),
            new Rule(),
            new ProgressBar { Name = "Copying files" }.Value(() => progress.Value)) { Spacing = 16 });

        using var app = TestApplication.Show(services);
        Assert.AreEqual("40 %", app.Find(Role.ProgressBar, "Copying files").Value);
        isCopying.Value = true;
        app.Turn();
        Assert.IsTrue(app.Find(Role.Status, "Backup").States.HasFlag(SemanticStates.Busy));
    }

    [TestMethod]
    public void Panes()
    {
        var (files, details) = (new Button("Files"), new Button("Details"));

        var panes = new HStack(
            new Plate(files).FocusScope(FocusScope.Pane),
            new Plate(details).FocusScope(FocusScope.Pane)) { Spacing = 3 };

        using var app = TestApplication.Show(panes);
        app.Activate();
        app.PressKey(Key.F6);
        app.PressKey(Key.F6);
        Assert.IsTrue(((Plate)files.Parent!).IsLit ^ ((Plate)details.Parent!).IsLit);
    }

    [TestMethod]
    public void Copy()
    {
        var progress = new State<double>(.4);
        var error = new State<string?>(null);

        var copy = new VStack(
            new ProgressBar { Name = "Copying files" }.Value(() => progress.Value).IsFailed(() => error.Value is not null),
            new TextBlock(() => error.Value ?? $"{progress.Value:P0} copied")) { Spacing = 4 };

        using var app = TestApplication.Show(copy);
        error.Value = "The disk is full";
        app.Turn();
        Assert.IsTrue(app.Find(Role.ProgressBar).States.HasFlag(SemanticStates.Invalid));
    }

    [TestMethod]
    public void Photo()
    {
        var alps = new Image("photos/alps.jpg") { Name = "The Alps", Width = 240, Height = 160, Fit = ImageFit.Cover };

        using var app = TestApplication.Show(alps);
        app.WaitUntil(() => alps.Error is not null);
        Assert.AreEqual(new SizeF64(240, 160), alps.Size);
    }

    [TestMethod]
    public void Logo()
    {
        // The sample reads a file of the current folder, which is the one of the tests.
        File.WriteAllText("logo.svg", """<svg xmlns="http://www.w3.org/2000/svg" width="40" height="20"><rect width="40" height="20" fill="#f80"/></svg>""");

        var file = SvgPicture.Load("logo.svg");
        var size = new Size32((int)Math.Ceiling(file.Size.Width), (int)Math.Ceiling(file.Size.Height));
        var logo = new Image(new PictureImage(file.Picture, new RectF64(PointF64.Zero, file.Size), size) { BlendSpace = BlendSpace.EncodedSrgb })
        {
            Name = "Logo",
            Height = 96,
        };

        using var app = TestApplication.Show(new VStack(logo) { HorizontalAlignment = HorizontalAlignment.Start });
        Assert.AreEqual(new SizeF64(192, 96), logo.Size);
        Assert.IsNull(logo.Error);
    }

    [TestMethod]
    [DataRow(1, true)]
    [DataRow(4, false)]
    public void AnSvgFileOfSomebodyElse_HasALimit(int depth, bool isComplete)
    {
        // Each group draws the one before it ten times. The last thing in the file is a red area, which comes only when all before it did.
        var groups = string.Concat(Enumerable.Range(1, depth).Select(static i => $"""<g id="g{i}">{string.Concat(Enumerable.Repeat($"""<use href="#g{i - 1}"/>""", 10))}</g>"""));
        File.WriteAllText($"foreign{depth}.svg", $"""<svg xmlns="http://www.w3.org/2000/svg" width="100" height="100"><defs><rect id="g0" width="100" height="50" fill="#08f" fill-opacity=".5"/>{groups}</defs><use href="#g{depth}"/><rect y="50" width="100" height="50" fill="#f00"/></svg>""");

        var foreign = SvgPicture.Load($"foreign{depth}.svg");
        var recorder = new PictureRecorder();
        recorder.Draw(foreign.Picture, maxWork: 4_000L * 100 * 100);
        var avatar = new Image(new PictureImage(recorder.Finish(), new RectF64(0, 0, 100, 100), new Size32(100, 100)))
        {
            Width = 100,
            Height = 100,
        };

        using var app = TestApplication.Show(new VStack(avatar) { HorizontalAlignment = HorizontalAlignment.Start });
        var pixels = app.Capture().ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque).Pixels;
        var red = 0;
        for (var i = 0; i < pixels.Length; i += 4)
        {
            red += pixels[i] > 230 && pixels[i + 1] < 30 && pixels[i + 2] < 30 ? 1 : 0;
        }

        Assert.AreEqual(isComplete, red > 1000, $"{red}");
    }

    [TestMethod]
    public void AnSvgFileThatNeverEnds_IsRefused()
    {
        var groups = string.Concat(Enumerable.Range(1, 9).Select(static i => $"""<g id="g{i}">{string.Concat(Enumerable.Repeat($"""<use href="#g{i - 1}"/>""", 10))}</g>"""));
        Assert.ThrowsExactly<InvalidDataException>(() => SvgPicture.Parse($"""<svg xmlns="http://www.w3.org/2000/svg" width="100" height="100"><defs><rect id="g0" width="100" height="50"/>{groups}</defs><use href="#g9"/></svg>"""));
    }

    [TestMethod]
    public void Links()
    {
        var isLogShown = new State<bool>(false);

        var links = new VStack(
            new Link("Read the guide", new Uri("https://xenoatom.github.io")),
            new Link("Show the log").Click(() => isLogShown.Value = true)) { Spacing = 4 };

        using var app = TestApplication.Show(links);
        app.Find(Role.Link, "Read the guide").Click();
        app.Find(Role.Link, "Show the log").Click();
        Assert.HasCount(1, app.System.Launcher.Links);
        Assert.IsTrue(isLogShown.Value);
    }

    [TestMethod]
    public void Packages()
    {
        var isLoading = new State<bool>(true);

        var packages = new If(() => isLoading.Value, () => new HStack(new Spinner(), "Reading the packages") { Spacing = 8 });

        using var app = TestApplication.Show(new VStack(packages));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsTrue(app.Find<Spinner>().States.HasFlag(SemanticStates.Busy));
        isLoading.Value = false;
        app.FinishMotion();
        Assert.IsEmpty(app.FindAll(Role.ProgressBar));
    }
}
