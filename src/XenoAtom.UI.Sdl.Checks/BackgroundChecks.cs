// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>What the system shows where a window has no picture yet: its background, and never black.</summary>
internal static class BackgroundChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("new-strip", static options => ShowsTheBackground(options, title: null)), ("new-strip-title", static options => ShowsTheBackground(options, new TitleBar()))];

    private static void ShowsTheBackground(CheckOptions options, TitleBar? title)
        => CheckRun.Start(options, () => new Window("Strip") { Width = 320, Height = 160, TitleBar = title, Content = new VStack(new Button("Go")).Padding(16) }, async (run, window) =>
        {
            // The one of a theme is there from its first frame on.
            foreach (var theme in new[] { Theme.Aubade, Theme.Nocturne })
            {
                window.Application!.Use(theme);
                await run.Settle();
                await run.ShowsItsScene(window);
                foreach (var size in new SizeF64?[] { new(500, 300), new(360, 400), null })
                {
                    await StripHasTheBackground(run, window, size);
                }

                run.User.Restore(window);
                await run.Settle();
            }
        });

    /// <summary>Makes a window larger while it cannot draw, and looks at the screen.</summary>
    /// <param name="size">The new size, or <see langword="null"/> for as large as the display.</param>
    private static async Task StripHasTheBackground(CheckRun run, Window window, SizeF64? size)
    {
        var before = run.User.TakePicture(window);
        var background = (ColorRgba8)window.Group!.Background;
        var after = run.User.TakeLarger(window, size, background);
        if (before is not null && after is not null)
        {
            run.Keep(after, "strip");
            CheckRun.IsTrue(after.Size.Width > before.Size.Width || after.Size.Height > before.Size.Height, $"The window is larger than {before.Size}: {after.Size}");
            var (strip, changed) = (0, 0);
            for (var y = 0; y < after.Size.Height; y++)
            {
                for (var x = 0; x < after.Size.Width; x++)
                {
                    var actual = GetPixel(after, x, y);
                    if (x >= before.Size.Width || y >= before.Size.Height)
                    {
                        strip += IsSame(actual, background) ? 0 : 1;
                    }
                    else
                    {
                        changed += IsSame(actual, GetPixel(before, x, y)) ? 0 : 1;
                    }
                }
            }

            CheckRun.AreEqual(0, strip, $"The count of pixels in the new part that are not {background}");
            CheckRun.AreEqual(0, changed, "The count of pixels of the last picture that have changed");
        }

        await run.Settle();
        await run.ShowsItsScene(window);
    }

    private static ColorRgba8 GetPixel(Bitmap picture, int x, int y)
    {
        var pixel = picture.Pixels.Slice((y * picture.Stride) + (x * 4), 4);
        return picture.Format == BitmapFormat.Bgra8Srgb ? new(pixel[2], pixel[1], pixel[0]) : new(pixel[0], pixel[1], pixel[2]);
    }

    private static bool IsSame(ColorRgba8 a, ColorRgba8 b) => Math.Abs(a.R - b.R) <= 1 && Math.Abs(a.G - b.G) <= 1 && Math.Abs(a.B - b.B) <= 1;
}
