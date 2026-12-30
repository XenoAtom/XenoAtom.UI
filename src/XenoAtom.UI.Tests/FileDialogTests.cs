// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The dialogs of the system for files. A test answers them.</summary>
[TestClass]
public sealed class FileDialogTests
{
    private static readonly string s_folder = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "somewhere"));

    [TestMethod]
    public void TheUser_ChoosesAFile()
    {
        FileGrant? file = null;
        using var app = Show(async owner => file = await FileDialog.OpenAsync(owner, new FileDialogFilter("Pictures", ["png", "jpg"])));
        app.Find(Role.Button).Click();
        var request = app.System.Dialogs.Open.Single();
        Assert.AreEqual(FileDialogKind.Open, request.Kind);
        Assert.IsFalse(request.AllowsSeveral);
        Assert.IsNotNull(request.Owner);
        Assert.AreEqual("Pictures", request.Filters.Single().Name);
        Assert.IsNull(file);

        app.System.Dialogs.Answer(Path.Combine(s_folder, "sea.png"));
        Assert.AreEqual("sea.png", file?.Name);
        Assert.AreEqual(Path.Combine(s_folder, "sea.png"), file?.Path);
        Assert.IsEmpty(app.System.Dialogs.Open);
    }

    [TestMethod]
    public void Cancel_GivesNoFile()
    {
        var answers = new List<object?>();
        using var app = Show(async owner =>
        {
            answers.Add(await FileDialog.OpenAsync(owner));
            answers.Add((await FileDialog.OpenSeveralAsync(owner)).Count);
            answers.Add(await FileDialog.SaveAsync(owner, "letter.txt"));
            answers.Add(await FileDialog.OpenFolderAsync(owner));
        });
        app.Find(Role.Button).Click();
        app.System.Dialogs.Cancel();
        Assert.IsTrue(app.System.Dialogs.Open.Single().AllowsSeveral);
        app.System.Dialogs.Cancel();
        Assert.AreEqual("letter.txt", app.System.Dialogs.Open.Single().SuggestedName);
        app.System.Dialogs.Cancel();
        Assert.AreEqual(FileDialogKind.Folder, app.System.Dialogs.Open.Single().Kind);
        app.System.Dialogs.Cancel();
        Assert.AreSequenceEqual([null, 0, null, null], answers);
        Assert.ThrowsExactly<InvalidOperationException>(app.System.Dialogs.Cancel);
    }

    [TestMethod]
    public void ASecondDialog_DoesNotOpen()
    {
        var answers = new List<int>();
        using var app = Show(async owner => answers.Add((await FileDialog.OpenSeveralAsync(owner)).Count));
        app.Find(Role.Button).Click();
        app.Find(Role.Button).Click();
        Assert.HasCount(1, app.System.Dialogs.Open);
        Assert.AreSequenceEqual([0], answers);
        app.System.Dialogs.Answer("a", "b");
        Assert.AreSequenceEqual([0, 2], answers);
        app.Find(Role.Button).Click();
        Assert.HasCount(1, app.System.Dialogs.Open);
    }

    [TestMethod]
    public void AnAgent_SeesThatADialogIsOpen()
    {
        using var app = Show(static async owner => await FileDialog.OpenAsync(owner));
        Assert.IsNull(app.Window.GetSemanticTree().Nodes[0].Help);
        app.Find(Role.Button).Click();
        Assert.AreEqual("A dialog of the system is open.", app.Window.GetSemanticTree().Nodes[0].Help);
        app.System.Dialogs.Cancel();
        Assert.IsNull(app.Window.GetSemanticTree().Nodes[0].Help);
    }

    [TestMethod]
    public void TheReason_ComesOut_WhenTheSystemHasNoDialog()
    {
        string? reason = null;
        using var app = Show(async owner =>
        {
            try
            {
                await FileDialog.OpenAsync(owner);
            }
            catch (IOException exception)
            {
                reason = exception.Message;
            }
        });
        app.Find(Role.Button).Click();
        app.System.Dialogs.Fail("There is no portal.");
        Assert.AreEqual("There is no portal.", reason);
        Assert.IsNull(app.Window.GetSemanticTree().Nodes[0].Help);
    }

    [TestMethod]
    public void AWindowThatCloses_GivesNoFile()
    {
        FileList? files = null;
        using var app = Show(static _ => Task.CompletedTask);
        Window second = null!;
        app.Run(() =>
        {
            second = new Window("Second") { Content = new TextBlock("Text") };
            app.Application.Show(second);
        });
        app.Run(async () => files = await FileDialog.OpenSeveralAsync(second));
        Assert.HasCount(1, app.System.Dialogs.Open);
        app.Run(second.Close);

        // A thread of the pool ends the wait.
        app.WaitUntil(() => files is not null);
        Assert.IsEmpty(files!);
        Assert.IsEmpty(app.System.Dialogs.Open);

        // It opens again, and has forgotten the first one.
        app.Run(() => app.Application.Show(second));
        app.Run(async () => files = await FileDialog.OpenSeveralAsync(second));
        app.System.Dialogs.Answer("a");
        Assert.HasCount(1, files!);
    }

    [TestMethod]
    public void TheApp_EndsTheWait()
    {
        using var end = new CancellationTokenSource();
        var isCanceled = false;
        using var app = Show(async owner =>
        {
            try
            {
                await new FileDialog(FileDialogKind.Open).ShowAsync(owner, end.Token);
            }
            catch (OperationCanceledException)
            {
                isCanceled = true;
            }
        });
        app.Find(Role.Button).Click();
        app.Run(end.Cancel);

        // A thread of the pool ends the wait.
        app.WaitUntil(() => isCanceled);
        Assert.IsEmpty(app.System.Dialogs.Open);
    }

    [TestMethod]
    public void WithoutAnOpenWindow_ItThrows()
        => Assert.ThrowsExactly<InvalidOperationException>(static () => FileDialog.OpenAsync(new TextBlock("Text")).AsTask().GetAwaiter().GetResult());

    [TestMethod]
    public async Task AGrant_ReadsAndWrites()
    {
        var folder = Directory.CreateTempSubdirectory("xaui-grant-");
        try
        {
            var file = new FileGrant(Path.Combine(folder.FullName, "a.txt"));
            await Assert.ThrowsExactlyAsync<FileNotFoundException>(async () => await file.OpenReadAsync());
            await using (var writer = new StreamWriter(await file.OpenWriteAsync()))
            {
                await writer.WriteAsync("A long text");
            }

            await using (var writer = new StreamWriter(await file.OpenWriteAsync()))
            {
                await writer.WriteAsync("Short");
            }

            using var reader = new StreamReader(await file.OpenReadAsync());
            Assert.AreEqual("Short", await reader.ReadToEndAsync());
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [TestMethod]
    public void AGrant_HasTheNameOfItsPath()
    {
        Assert.AreEqual("a.txt", new FileGrant(Path.Combine(s_folder, "a.txt")).Name);
        Assert.AreEqual("somewhere", new FileGrant(s_folder + Path.DirectorySeparatorChar).Name);
        var root = Path.GetPathRoot(s_folder)!;
        Assert.AreEqual(root, new FileGrant(root).Name);
        Assert.IsTrue(Path.IsPathFullyQualified(new FileGrant("a.txt").Path!));
        Assert.AreEqual("a.txt, b.txt", new FileList(["a.txt", "b.txt"]).ToString());
    }

    private static TestApplication Show(Func<Button, Task> ask)
    {
        var button = new Button("Ask");
        button.Click(async () => await ask(button));
        return TestApplication.Show(button);
    }
}
