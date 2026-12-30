// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Text;
using XenoAtom.Drawing;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>Files, pictures and formats of an app in the clipboard. No test here touches the clipboard of the computer.</summary>
[TestClass]
public sealed class ClipboardFormatTests
{
    private const string Own = "application/x-xaui-test";

    private static ImmutableArray<FileGrant> Files => [new FileGrant(Path.Combine(Path.GetTempPath(), "a é, #1.txt")), new FileGrant(Path.Combine(Path.GetTempPath(), "b"))];

    [TestMethod]
    public void MacOS_KeepsAllForms()
    {
        if (!OperatingSystem.IsMacOS())
        {
            Assert.Inconclusive("Only macOS has pasteboards.");
        }

        var pasteboard = MacClipboard.CreateOwn();
        try
        {
            Assert.IsNull(MacClipboard.Get(pasteboard, Own));
            Assert.AreEqual(ClipboardFiles.None, MacClipboard.GetFiles(pasteboard));
            var data = new ClipboardData { Text = "Grüße\n你好", [Own] = new byte[] { 1, 0, 2 }, [ClipboardData.Png] = new byte[] { 3 } };
            MacClipboard.Set(pasteboard, data, Files);
            Assert.AreEqual("Grüße\n你好", MacClipboard.GetText(pasteboard));
            CollectionAssert.AreEqual(new byte[] { 1, 0, 2 }, MacClipboard.Get(pasteboard, Own));
            CollectionAssert.AreEqual(new byte[] { 3 }, MacClipboard.Get(pasteboard, ClipboardData.Png));

            // macOS writes a letter with an accent as two characters. It is the same file.
            CollectionAssert.AreEqual(Files.Select(static file => file.Path).ToArray(), MacClipboard.GetFiles(pasteboard).Files.Select(static file => file.Path!.Normalize()).ToArray());

            MacClipboard.Set(pasteboard, new ClipboardData { Text = "next" }, []);
            Assert.IsNull(MacClipboard.Get(pasteboard, Own));
            Assert.AreEqual(0, MacClipboard.GetFiles(pasteboard).Files.Count);
        }
        finally
        {
            MacClipboard.ReleaseOwn(pasteboard);
        }
    }

    [TestMethod]
    [Timeout(8_000)]
    public void EachForm_ComesBackThroughSdl()
    {
        IPlatformClipboard clipboard = null!;
        PlayedPlatform.Run(Create, Play);
        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            yield return () => platform.FrameCount > 0;
            Assert.AreNotEqual("cocoa", SDL_GetCurrentVideoDriver());
            var all = Task.Run(async () =>
            {
                await clipboard.SetAsync(new ClipboardData { Text = "two", Files = new FileList(Files), IsCut = true, [Own] = new byte[] { 1, 0, 2 }, ["application/x-empty"] = default });
                var first = (await clipboard.GetTextAsync(), await clipboard.GetAsync(Own), await clipboard.GetFilesAsync(), await clipboard.GetAsync(ClipboardData.Png));
                await clipboard.SetTextAsync("next");
                var second = (await clipboard.GetTextAsync(), await clipboard.GetAsync(Own), await clipboard.GetFilesAsync());
                await clipboard.SetAsync(new ClipboardData());
                return (first, second, third: await clipboard.GetTextAsync());
            });
            _ = all.ContinueWith(_ => platform.Wake(), TaskScheduler.Default);
            yield return () => all.IsCompleted;
            var ((text, own, files, png), (nextText, nextOwn, nextFiles), empty) = all.GetAwaiter().GetResult();
            Assert.AreEqual("two", text);
            CollectionAssert.AreEqual(new byte[] { 1, 0, 2 }, own);
            Assert.IsNull(png);
            Assert.IsTrue(files.IsCut);
            CollectionAssert.AreEqual(Files.Select(static file => file.Path).ToArray(), files.Files.Select(static file => file.Path).ToArray());
            Assert.AreEqual("next", nextText);
            Assert.IsNull(nextOwn);
            Assert.AreEqual(ClipboardFiles.None, nextFiles);
            Assert.IsNull(empty);
        }

        Window Create()
        {
            clipboard = Application.Current.Clipboard!;
            return new Window("Test");
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Linux_WritesLinksThatItReads(bool isCut)
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("The paths are those of Unix.");
        }

        var formats = SharedClipboard.CreateFormats(new ClipboardData { Text = "ü", IsCut = isCut, [Own] = new byte[] { 1 } }, Files);
        Assert.AreEqual("ü", Encoding.UTF8.GetString(formats["UTF8_STRING"].Span));
        Assert.AreEqual(isCut, formats.ContainsKey("application/x-kde-cutselection"));
        foreach (var name in new[] { "text/uri-list", "x-special/gnome-copied-files" })
        {
            CollectionAssert.AreEqual(Files.Select(static file => file.Path).ToArray(), SdlClipboard.ReadLinks(formats[name].Span).Select(static file => file.Path).ToArray());
        }

        Assert.StartsWith(isCut ? "cut\nfile:///" : "copy\nfile:///", Encoding.UTF8.GetString(formats["x-special/gnome-copied-files"].Span));
    }

    [TestMethod]
    public void Links_ThatAreNoFilesHere_AreLeftOut()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("The paths are those of Unix.");
        }

        var text = $"# a comment\r\nfile:///a%20b\r\nhttps://example.com/c\r\nfile://localhost/d\r\nfile://other-computer/e\r\nfile://{Environment.MachineName}/f\r\nfile:\r\n/g\r\nfile:///bad%00name\r\nfile:///h%25%23\0";
        CollectionAssert.AreEqual(new[] { "/a b", "/d", "/f", "/h%#" }, SdlClipboard.ReadLinks(Encoding.UTF8.GetBytes(text)).Select(static file => file.Path).ToArray());
    }

    [TestMethod]
    public void Windows_WritesFilesThatItReads()
    {
        var bytes = WindowsClipboard.CreateFiles(Files);
        CollectionAssert.AreEqual(Files.Select(static file => file.Path).ToArray(), WindowsClipboard.ReadFiles(bytes).Select(static file => file.Path).ToArray());

        // Windows gives more memory than somebody has asked for, and a program can give less than it says.
        Assert.AreEqual(2, WindowsClipboard.ReadFiles([.. bytes, 0, 0, 7, 7]).Count);
        for (var length = 0; length < bytes.Length; length++)
        {
            Assert.IsLessThanOrEqualTo(2, WindowsClipboard.ReadFiles(bytes.AsSpan(0, length)).Count);
        }
    }

    [TestMethod]
    public void Windows_GivesAPictureInTheOlderForm()
    {
        byte[] pixels = [255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 0, 0, 0, 0, 10, 20, 30, 255, 1, 2, 3, 255];
        var png = new Bitmap(new Size32(2, 3), BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight, pixels).Encode(new PngEncodeOptions());
        var bitmap = WindowsClipboard.CreateBitmap(png)!;
        var back = Bitmap.Decode(WindowsClipboard.ToPng(bitmap)!).ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight);
        Assert.AreEqual(new Size32(2, 3), back.Size);

        // What is transparent is white.
        (pixels[12], pixels[13], pixels[14], pixels[15]) = (255, 255, 255, 255);
        CollectionAssert.AreEqual(pixels, Enumerable.Range(0, 3).SelectMany(y => back.GetRow(y)[..8].ToArray()).ToArray());
        for (var length = 0; length < bitmap.Length; length++)
        {
            // It is damaged, and throws nothing.
            _ = WindowsClipboard.ToPng(bitmap.AsSpan(0, length));
        }

        // The number of bits, and that of the colors.
        foreach (var (place, value) in new[] { (14, 0), (14, 255), (15, 255), (35, 255) })
        {
            var damaged = bitmap.ToArray();
            damaged[place] = (byte)value;
            _ = WindowsClipboard.ToPng(damaged);
        }

        Assert.IsNull(WindowsClipboard.CreateBitmap([1, 2, 3]));
    }
}
