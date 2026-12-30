// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What an app does with files beside opening them: their icons, their links, the trash and other apps.</summary>
[TestClass]
public sealed class FileServiceTests
{
    [TestMethod]
    public void AnIcon_ComesFromTheEnding()
    {
        Assert.AreSame(Icons.Image, FileIcons.Get("holiday.JPG"));
        Assert.AreSame(Icons.Code, FileIcons.Get("/src.old/Program.cs"));
        Assert.AreSame(Icons.Archive, FileIcons.Get("a.tar.gz"));
        Assert.AreSame(Icons.Display, FileIcons.Get("talk.pptx"));
        foreach (var name in new[] { "", ".", "README", "a.", "folder.zip/file", "a.unknown", "a." + new string('x', 300), ".gitignore" })
        {
            Assert.AreSame(Icons.File, FileIcons.Get(name), name);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        FileIcons.Get("holiday.JPG");
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [TestMethod]
    [DataRow("a b.txt")]
    [DataRow("100%41 #1?.txt")]
    [DataRow("é+ü&,;=.txt")]
    public void ALink_LeadsBackToTheFile(string name)
    {
        var path = Path.Combine(Path.GetTempPath(), name);
        var link = new FileGrant(path).GetLink()!;
        Assert.IsTrue(link.IsFile);
        Assert.AreEqual("", link.Fragment + link.Query);
        Assert.AreEqual(path, new Uri(link.AbsoluteUri).LocalPath);
        Assert.IsNull(new Token().GetLink());
    }

    [TestMethod]
    public void WhatIsInTheTrash_ComesBack()
    {
        using var app = TestApplication.Show(new TextBlock("x"));
        var trash = app.Application.Trash!;
        IReadOnlyList<TrashResult> results = [];
        app.Run(async () => results = await trash.MoveAsync(new FileList(["/x/a", "/x/b"])));
        Task? again = null;
        app.Run(async () =>
        {
            await trash.RestoreAsync(results[0]);
            again = trash.RestoreAsync(results[0]).AsTask();
        });
        Assert.AreEqual("b", app.System.Trash.Files.Single().Name);
        Assert.AreEqual("a", app.System.Trash.Restored.Single().Name);
        Assert.IsInstanceOfType<IOException>(again!.Exception!.InnerException);
        Assert.ThrowsExactly<NotSupportedException>(() => trash.RestoreAsync(results[1] with { Place = null }));
        Assert.ThrowsExactly<ArgumentException>(() => trash.RestoreAsync(default));
    }

    [TestMethod]
    public void TheTrash_OfATest_TouchesNoFile()
    {
        using var app = new TestApplication(static () => new Window("Test") { Content = new TextBlock("Files") });
        app.System.Trash.Answer = static file => file.Name == "locked" ? new IOException("It is locked.") : null;
        IReadOnlyList<TrashResult>? results = null;
        app.Run(async () => results = await app.Application.Trash!.MoveAsync(new FileList(["/x/a", "/x/locked", "/x/b"])));
        CollectionAssert.AreEqual(new[] { "a", "b" }, app.System.Trash.Files.Select(static file => file.Name).ToArray());
        Assert.AreEqual("It is locked.", results!.Single(static result => !result.IsMoved).Error!.Message);
    }

    [TestMethod]
    public void ALauncher_OpensFiles()
    {
        using var app = new TestApplication(static () => new Window("Test") { Content = new TextBlock("Files") });
        app.Run(async () =>
        {
            var launcher = app.Application.Launcher!;
            await launcher.OpenAsync(new FileGrant("/x/a"));
            await launcher.ShowInFolderAsync(new FileGrant("/x/b"));
        });
        Assert.AreEqual("a", app.System.Launcher.Files.Single().Name);
        Assert.AreEqual("b", app.System.Launcher.ShownFiles.Single().Name);
        Assert.IsEmpty(app.System.Launcher.Links);
    }

    [TestMethod]
    public void APlatform_OpensTheLinkOfAFile_WhenItKnowsNoFiles()
    {
        var links = new LinksOnly();
        IPlatformLauncher launcher = links;
        Assert.IsTrue(launcher.OpenAsync(new FileGrant(Path.Combine(Path.GetTempPath(), "a b"))).Result);
        Assert.EndsWith("/a%20b", links.Last!.AbsoluteUri);
        Assert.IsFalse(launcher.OpenAsync(new Token()).Result);
        Assert.IsFalse(launcher.ShowInFolderAsync(new FileGrant("/x")).Result);
    }

    private sealed class Token() : FileGrant("token.txt", path: null);

    private sealed class LinksOnly : IPlatformLauncher
    {
        public Uri? Last { get; private set; }

        public ValueTask<bool> OpenAsync(Uri link, CancellationToken cancellationToken = default)
        {
            Last = link;
            return new ValueTask<bool>(true);
        }
    }
}
