// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>Controls that need more of the system than a pointer and keys: a seam that is dragged, a file with an image, and links.</summary>
internal static class ControlChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("splitter", MovesASeam), ("image", ShowsAFile), ("field", ShowsAnError), ("link", OpensAnAddress)];

    private static void MovesASeam(CheckOptions options)
    {
        var splitter = new Splitter(new Plate("Rooms"), new Plate("Plants"));
        CheckRun.Start(options, () => new Window("Splitter") { Width = 320, Height = 160, Content = splitter }, async (run, window) =>
        {
            await run.ShowsItsScene(window);
            Activate(run, window);
            await run.Until(() => window.IsActive);
            var seam = splitter.Children.ToArray().OfType<SplitterHandle>().Single();
            var from = RealUser.GetCenter(seam);
            run.User.Move(window, from);
            run.User.Press(PointerButton.Left);
            for (var i = 1; i <= 10; i++)
            {
                run.User.Move(window, new PointF64(from.X + (6 * i), from.Y));
                await Task.Delay(10);
            }

            await run.Until(() => Math.Abs(RealUser.GetCenter(seam).X - from.X - 60) <= 1, "The seam follows the pointer.");
            run.User.Release(PointerButton.Left);
            await run.Until(() => !seam.IsPressed);
            await run.ShowsItsScene(window);

            var share = splitter.Share;
            run.User.Type(Key.Tab);
            await run.Until(() => seam.IsFocused);
            run.User.Type(Key.Left);
            await run.Until(() => splitter.Share < share);
            await run.ShowsItsScene(window);
        });
    }

    private static void ShowsAFile(CheckOptions options)
    {
        var folder = Directory.CreateTempSubdirectory("xaui-check");
        try
        {
            var path = Path.Combine(folder.FullName, "evening.png");
            File.WriteAllBytes(path, CreatePicture().Encode(new PngEncodeOptions()));
            var (image, missing) = (new Image(path) { Name = "Evening", Width = 160, Height = 100 }, new Image(Path.Combine(folder.FullName, "nothing.png")) { Name = "Nothing", Width = 100, Height = 100 });
            CheckRun.Start(options, () => new Window("Image") { Width = 320, Height = 160, Content = new HStack(image, missing) { Spacing = 8, Padding = new InsetsF64(16) } }, async (run, window) =>
            {
                await run.Until(() => image.Shown is not null && missing.Error is not null);
                await run.ShowsItsScene(window);
            });
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static void ShowsAnError(CheckOptions options)
    {
        var port = new State<int>(80);
        var box = TextBox.For<int>().Value(port).Validate(static port => port is > 0 and < 65536 ? null : "Use a number from 1 to 65535.");
        var field = new Field("Port", box) { Help = "The server listens here" };
        CheckRun.Start(options, () => new Window("Field") { Width = 360, Height = 160, Content = new Form(field) { Padding = new InsetsF64(16) } }, async (run, window) =>
        {
            await run.ShowsItsScene(window);
            Activate(run, window);
            await run.Until(() => window.IsActive);

            // A click on the label is one for its control.
            run.User.Click(field.LabelPart);
            await run.Until(() => box.IsFocused);
            run.User.Type(Key.A, KeyModifiers.Control);
            run.User.Type(Key.F);
            run.User.Type(Key.Enter);
            await run.Until(() => field.ShownError is not null);
            await run.ShowsItsScene(window);
            CheckRun.AreEqual(80, port.Value);
        });
    }

    private static void OpensAnAddress(CheckOptions options)
    {
        if (Environment.GetEnvironmentVariable("CHECK_OPENED") is not { Length: > 0 } opened)
        {
            throw new CheckSkippedException("Only the scripts have a browser that opens nothing.");
        }

        // The second part is no program and no argument of its own.
        const string Address = "https://example.org/?a=1&b=$(touch%20no);--help";
        var links = new[] { new Link("Page", new Uri(Address)), new Link("Nobody", new Uri("https://nobody.example/")), new Link("File", new Uri("file:///etc/hosts")) };
        CheckRun.Start(options, () => new Window("Link") { Width = 420, Height = 220, Content = new HStack(links) { Spacing = 16, Padding = new InsetsF64(16) } }, async (run, window) =>
        {
            File.Delete(opened);
            await run.ShowsItsScene(window);
            Activate(run, window);
            await run.Until(() => window.IsActive);
            run.User.Click(links[0]);
            await run.Until(() => File.Exists(opened) && File.ReadAllText(opened).EndsWith('\n'));
            CheckRun.AreEqual(Address + "\n", File.ReadAllText(opened));
            CheckRun.AreEqual(0, window.Layers.Count);

            // Nothing opens these two, so they show their address.
            foreach (var link in links[1..])
            {
                run.User.Click(link);
                await run.Until(() => window.Layers.Count == 1);
                await run.ShowsItsScene(window);
                run.User.Type(Key.Escape);
                await run.Until(() => window.Layers.Count == 0);
                await run.Settle();
            }

            CheckRun.AreEqual(Address + "\n", File.ReadAllText(opened));
        });
    }

    private static void Activate(CheckRun run, Window window)
    {
        if (!run.User.CanActivate)
        {
            throw new CheckSkippedException($"No program can play the user with {run.Platform.Driver}.");
        }

        window.Activate();
    }

    private static Bitmap CreatePicture()
    {
        const int Width = 320;
        const int Height = 200;
        return Bitmap.Create(new Size32(Width, Height), BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, 0, static (pixels, _) =>
        {
            for (var i = 0; i < Width * Height; i++)
            {
                (pixels[4 * i], pixels[(4 * i) + 1], pixels[(4 * i) + 2], pixels[(4 * i) + 3]) = ((byte)(i % Width / 2), (byte)(i / Width), 120, 255);
            }
        });
    }
}
