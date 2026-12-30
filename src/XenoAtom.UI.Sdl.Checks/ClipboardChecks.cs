// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.


using System.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>Files, pictures and formats of an application in the real clipboard. This never runs where the clipboard belongs to somebody.</summary>
internal static class ClipboardChecks
{
    private const string Own = "application/x-xaui-check";

    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("clipboard-formats", FormatsAreShared), ("clipboard-windows", FormatsComeBackOnWindows)];

    private static void FormatsAreShared(CheckOptions options)
    {
        if (!OperatingSystem.IsLinux())
        {
            throw new CheckSkippedException("The clipboard belongs to the user.");
        }

        var box = new TextBox();
        CheckRun.Start(options, () => new Window("Checks") { Content = box }, async (run, window) =>
        {
            // The clipboard of Wayland takes data only from a window with the keyboard.
            if (!run.User.CanActivate)
            {
                throw new CheckSkippedException($"No program can play the user with {run.Platform.Driver}.");
            }

            window.Activate();
            await run.Until(() => window.IsActive);
            run.User.Click(box);
            await run.Until(() => box.IsFocused);
            await run.Settle();
            var clipboard = Application.Current.Clipboard!;
            var (picture, long_) = (CreatePicture(), CreateLong());
            await clipboard.SetAsync(new ClipboardData { Text = "Gr\u00FC\u00DFe", Files = CreateFiles(), IsCut = true, [ClipboardData.Png] = picture, [Own] = long_ });
            CheckRun.AreEqual("Gr\u00FC\u00DFe", run.User.Clipboard);
            CheckRun.AreEqual("file:///tmp/a%20%C3%A9.txt\r\nfile:///tmp/b\r\n", Encoding.UTF8.GetString(run.User.GetClipboard("text/uri-list")));
            CheckRun.AreEqual("cut\nfile:///tmp/a%20%C3%A9.txt\nfile:///tmp/b", Encoding.UTF8.GetString(run.User.GetClipboard("x-special/gnome-copied-files")));
            CheckRun.AreEqual("1", Encoding.UTF8.GetString(run.User.GetClipboard("application/x-kde-cutselection")));
            CheckRun.IsTrue(run.User.GetClipboard(ClipboardData.Png).AsSpan().SequenceEqual(picture));
            CheckRun.IsTrue(run.User.GetClipboard(Own).AsSpan().SequenceEqual(long_), "The long data is not the same.");
            await ComesBack(clipboard, picture, long_);

            // Now another program copies.
            run.User.SetClipboard("text/uri-list", "file:///tmp/c%25\r\nhttps://example.com/\r\n"u8.ToArray());
            await run.Settle();
            var files = await clipboard.GetFilesAsync();
            CheckRun.IsTrue(!files.IsCut);
            CheckRun.AreEqual("/tmp/c%", string.Join('|', files.Files.Select(static file => file.Path)));
            CheckRun.IsTrue(await clipboard.GetAsync(Own) is null);

            run.User.SetClipboard("x-special/gnome-copied-files", "cut\nfile:///tmp/d"u8.ToArray());
            await run.Settle();
            files = await clipboard.GetFilesAsync();
            CheckRun.IsTrue(files.IsCut);
            CheckRun.AreEqual("/tmp/d", string.Join('|', files.Files.Select(static file => file.Path)));

            run.User.SetClipboard(ClipboardData.Png, picture);
            await run.Settle();
            CheckRun.IsTrue((await clipboard.GetAsync(ClipboardData.Png)).AsSpan().SequenceEqual(picture));
            CheckRun.AreEqual(ClipboardFiles.None, await clipboard.GetFilesAsync());

            run.User.SetClipboard(Own, long_);
            await run.Settle();
            CheckRun.IsTrue((await clipboard.GetAsync(Own)).AsSpan().SequenceEqual(long_), "The long data of the other program is not the same.");
        });
    }

    private static void FormatsComeBackOnWindows(CheckOptions options)
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("CHECK_CLIPBOARD") is null)
        {
            throw new CheckSkippedException("With CHECK_CLIPBOARD it takes the clipboard of the user of Windows.");
        }

        CheckRun.Start(options, () => new Window("Checks") { Content = new TextBox() }, async (run, window) =>
        {
            var clipboard = Application.Current.Clipboard!;
            var (picture, long_) = (CreatePicture(), CreateLong());
            await clipboard.SetAsync(new ClipboardData { Text = "Gr\u00FC\u00DFe", Files = CreateFiles(), IsCut = true, [ClipboardData.Png] = picture, [Own] = long_ });
            await ComesBack(clipboard, picture, long_);

            // SDL reads the text itself, and makes a file of the older form of the picture.
            CheckRun.AreEqual("Gr\u00FC\u00DFe", await clipboard.GetTextAsync());
            await clipboard.SetTextAsync("next");
            CheckRun.IsTrue(await clipboard.GetAsync(Own) is null && await clipboard.GetAsync(ClipboardData.Png) is null);
            CheckRun.AreEqual(ClipboardFiles.None, await clipboard.GetFilesAsync());
        });
    }

    private static async Task ComesBack(IPlatformClipboard clipboard, byte[] picture, byte[] own)
    {
        CheckRun.IsTrue((await clipboard.GetAsync(ClipboardData.Png)).AsSpan().StartsWith(picture), "The picture does not come back.");
        CheckRun.IsTrue((await clipboard.GetAsync(Own)).AsSpan().StartsWith(own), "The own format does not come back.");
        var files = await clipboard.GetFilesAsync();
        CheckRun.IsTrue(files.IsCut);
        CheckRun.AreEqual(string.Join('|', CreateFiles().Select(static file => file.Path)), string.Join('|', files.Files.Select(static file => file.Path)));
    }

    private static FileList CreateFiles() => OperatingSystem.IsWindows() ? new FileList([new FileGrant(@"C:\a \u00E9.txt"), new FileGrant(@"C:\b")]) : new FileList([new FileGrant("/tmp/a \u00E9.txt"), new FileGrant("/tmp/b")]);

    private static byte[] CreatePicture()
        => new Bitmap(new Size32(2, 2), BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight, new byte[] { 255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 9, 9, 9, 255 }).Encode(new PngEncodeOptions());

    /// <summary>X11 sends more than it can in one piece in several.</summary>
    private static byte[] CreateLong()
    {
        var bytes = new byte[3_000_000];
        new Random(5).NextBytes(bytes);
        return bytes;
    }
}
