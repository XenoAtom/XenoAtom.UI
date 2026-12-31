// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Names and files of somebody else, at the places where the framework itself shows them.</summary>
[TestClass]
public sealed class ForeignTextTests
{
    private const string Turned = "photo\u202Egpj.exe";
    private const string Shown = "photo\uFFFDgpj.exe";

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void WhatIsDragged_IsSeenAsItIs(bool isFile)
    {
        var source = new Plate(new TextBlock("Source")).Drag(() => new DragData(isFile ? new FileList([$"/tmp/{Turned}"]) : Turned));
        using var app = TestApplication.Show(new VStack(source, new TextBlock("Target") { Height = 80 }));
        var from = app.Find<TextBlock>(static text => text.Text == "Source").Node.Bounds.Center;
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = from });
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = from, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(from.X, from.Y + 40), HeldButtons = PointerButtons.Left });
        Assert.IsNotNull(app.Find<TextBlock>(static text => text.Text == Shown));
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = from, Button = PointerButton.Left });
    }

    [TestMethod]
    public void TheAddressOfALink_IsSeenAsItIs_AndCopiedAsItWas()
    {
        var address = new Uri($"{Turned}\nCopy", UriKind.Relative);
        using var app = TestApplication.Show(new Link { Address = address });
        app.Find(Role.Link, $"{Shown}\u240ACopy").Click();
        Assert.IsFalse(app.GetTree().Contains('\u202E'));
        app.Find(Role.Button, "Copy").Click();
        Assert.AreEqual(address.OriginalString, app.System.Clipboard.Text);
    }

    [TestMethod]
    public async Task APipeWithSomethingInIt_IsNoPicture()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var path = Path.Combine(Path.GetTempPath(), $"xaui-{Guid.NewGuid():N}.png");
        using (var process = Process.Start("mkfifo", [path]))
        {
            process.WaitForExit();
            Assert.AreEqual(0, process.ExitCode);
        }

        try
        {
            using var pipe = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite, bufferSize: 0);
            pipe.Write("\u0089PNG"u8);
            var loading = Task.Run(async () => await new ImageCache().LoadAsync(path, ImageFit.Contain, new SizeF64(10, 10), isAgain: false, CancellationToken.None));
            Assert.AreSame(loading, await Task.WhenAny(loading, Task.Delay(TimeSpan.FromSeconds(20))));
            Assert.IsNotNull(loading.Exception);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
