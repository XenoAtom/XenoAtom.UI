// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.


using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What an application copies in several forms.</summary>
[TestClass]
public sealed class ClipboardDataTests
{
    private const string Own = "application/x-takes";

    [TestMethod]
    public async Task EachForm_ComesBack()
    {
        using var app = new TestApplication(static () => new Window("Test"));
        var played = app.System.Clipboard;
        IPlatformClipboard clipboard = played;
        await clipboard.SetAsync(new ClipboardData { Text = "a", Files = new FileList(["/tmp/a"]), IsCut = true, [Own] = new byte[] { 1 } });
        Assert.AreEqual("a", played.Text);
        CollectionAssert.AreEqual(new byte[] { 1 }, await clipboard.GetAsync(Own));
        Assert.IsNull(await clipboard.GetAsync(ClipboardData.Png));
        var files = await clipboard.GetFilesAsync();
        Assert.IsTrue(files.IsCut);
        Assert.AreEqual("a", files.Files.Single().Name);

        // A text takes the place of everything.
        await clipboard.SetTextAsync("b");
        Assert.AreEqual(ClipboardFiles.None, await clipboard.GetFilesAsync());
        Assert.IsNull(await clipboard.GetAsync(Own));

        played.Fails = true;
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () => await clipboard.SetAsync(new ClipboardData { Text = "c" }));
        Assert.AreEqual("b", played.Text);
    }

    [TestMethod]
    public async Task AClipboardForTexts_TakesTheText()
    {
        var texts = new Texts();
        IPlatformClipboard clipboard = texts;
        await clipboard.SetAsync(new ClipboardData { Text = "a", [Own] = new byte[] { 1 } });
        Assert.AreEqual("a", texts.Text);
        Assert.IsNull(await clipboard.GetAsync(Own));
        Assert.AreEqual(ClipboardFiles.None, await clipboard.GetFilesAsync());
        await Assert.ThrowsExactlyAsync<NotSupportedException>(async () => await clipboard.SetAsync(new ClipboardData { [Own] = new byte[] { 1 } }));
        Assert.AreEqual("a", texts.Text);
    }

    [TestMethod]
    public void AFormat_HasAName() => Assert.ThrowsExactly<ArgumentException>(static () => new ClipboardData { [""] = default });

    /// <summary>A window system that knows no more than texts.</summary>
    private sealed class Texts : IPlatformClipboard
    {
        public string? Text { get; private set; }

        public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default) => new(Text);

        public ValueTask SetTextAsync(string text, CancellationToken cancellationToken = default)
        {
            Text = text;
            return default;
        }
    }
}
