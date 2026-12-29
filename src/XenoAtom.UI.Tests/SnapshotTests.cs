// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The files of an app, a control and a region, and what happens when they differ.</summary>
[TestClass]
public sealed class SnapshotTests
{
    private string _folder = "";

    [TestInitialize]
    public void CreateFolder() => _folder = Directory.CreateTempSubdirectory("XenoAtom.UI.").FullName;

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void Counter()
    {
        using var app = new TestApplication(CounterTests.CreateCounter);
        app.Resize(new SizeF64(360, 200));
        app.Verify();
        var button = app.Find(Role.Button, "Click");
        button.Hover();
        button.Verify("Hovered");
        app.Verify("Corner", RectF64.FromSize(0, 0, 80, 40));
    }

    [TestMethod]
    public void ANewTest_Fails_AndNobodyAcceptsItsFiles()
    {
        using var app = TestApplication.Show("Text");
        Assert.IsNotNull(CatchFailure("New", app));
        Assert.IsTrue(File.Exists(GetPath("New.received.txt")));
        Assert.IsTrue(File.Exists(GetPath("New.received.png")));
        Assert.IsFalse(File.Exists(GetPath("New.verified.png")));
    }

    [TestMethod]
    public void ADifference_IsMarked()
    {
        var text = new TextBlock("First");
        using var app = TestApplication.Show(text);
        Accept("Same", app);
        Assert.IsNull(CatchFailure("Same", app));

        // Another label is in the tree and in the picture.
        text.Text = "Second";
        app.Turn();
        var failure = CatchFailure("Same", app);
        Assert.Contains("Second", failure!.Message);
        Assert.IsTrue(File.Exists(GetPath("Same.received.marked.png")));
        Assert.Contains("pixels differ", CatchPictureFailure().Message);

        app.Resize(new SizeF64(100, 50));
        Assert.Contains("sizes differ", CatchPictureFailure().Message);

        Exception CatchPictureFailure()
            => Assert.Throws<Exception>(() => Snapshots.Verify(GetPath("Same"), File.ReadAllText(GetPath("Same.verified.txt")), app.Capture(), isAgain: true));
    }

    [TestMethod]
    public void FilesOfAnEarlierRun_AreGone()
    {
        var text = new TextBlock("First");
        using var app = TestApplication.Show(text);
        Accept("Same", app);
        text.Text = "Second";
        app.Turn();
        CatchFailure("Same", app);
        Assert.HasCount(3, Directory.GetFiles(_folder, "*.received.*"));
        text.Text = "First";
        app.Turn();
        Assert.IsNull(CatchFailure("Same", app));
        Assert.IsEmpty(Directory.GetFiles(_folder, "*.received.*"));
    }

    [TestMethod]
    public void AFolder_IsCreated()
    {
        using var app = TestApplication.Show("Text");
        Assert.IsNotNull(CatchFailure("New/Test", app));
        Assert.IsTrue(File.Exists(GetPath("New/Test.received.png")));
    }

    [TestMethod]
    public void TheSamePixels_InOtherBytes_AreEqual()
    {
        using var app = TestApplication.Show("Text");
        Accept("Same", app);
        var path = GetPath("Same.verified.png");
        var bytes = File.ReadAllBytes(path);
        Bitmap.Load(path).Save(path, new PngEncodeOptions { CompressionLevel = 0 });
        Assert.IsFalse(bytes.AsSpan().SequenceEqual(File.ReadAllBytes(path)));
        Assert.IsNull(CatchFailure("Same", app));
    }

    private string GetPath(string name) => Path.Combine(_folder, name);

    private void Accept(string name, TestApplication app)
    {
        CatchFailure(name, app);
        foreach (var extension in new[] { "txt", "png" })
        {
            File.Move(GetPath($"{name}.received.{extension}"), GetPath($"{name}.verified.{extension}"));
        }
    }

    private Exception? CatchFailure(string name, TestApplication app)
    {
        try
        {
            Snapshots.Verify(GetPath(name), app.GetTree(), app.Capture(), isAgain: true);
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }
}
