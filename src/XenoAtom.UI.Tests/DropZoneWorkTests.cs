// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a place for files says of its work is true for all of it, and a source loses no file that nobody has got.</summary>
[TestClass]
public sealed class DropZoneWorkTests
{
    private static readonly FileDialogFilter s_pictures = new("Pictures", ["png"]);

    private readonly List<string> _said = [];

    [TestMethod]
    [DataRow(DropEffect.Copy | DropEffect.Move, false, "Copy", "a.png")]
    [DataRow(DropEffect.Copy | DropEffect.Move, true, "Copy", "a.png")]
    [DataRow(DropEffect.Move, false, "None", "")]
    [DataRow(DropEffect.Move, true, "None", "")]
    public void TheSource_KeepsTheFilesThatWereLeftOut(DropEffect allowed, bool hasWork, string effect, string taken)
    {
        var files = new List<string>();
        var zone = hasWork
            ? new DropZone("Drop here").TakeFiles(async some => { await Task.Yield(); files.AddRange(some.Select(static file => file.Name)); }, s_pictures)
            : new DropZone("Drop here").TakeFiles((FileList some) => files.AddRange(some.Select(static file => file.Name)), s_pictures);
        using var app = Show(zone, Files(allowed, "/tmp/a.png", "/tmp/b.txt"));
        app.Find(Role.Text, "files").DragTo(app.Find<DropZone>());
        app.WaitUntil(() => zone.State != DropZoneState.Working);
        Assert.AreEqual($"ended {effect}", string.Join('|', _said));
        Assert.AreEqual(taken, string.Join(' ', files));
    }

    [TestMethod]
    public void FilesThatCanOnlyMove_AreTakenWhenAllOfThemFit()
    {
        var zone = new DropZone("Drop here").TakeFiles(static (FileList _) => { }, s_pictures);
        using var app = Show(zone, Files(DropEffect.Move, "/tmp/a.png"));
        app.Find(Role.Text, "files").DragTo(app.Find<DropZone>());
        Assert.AreEqual("ended Move", string.Join('|', _said));
    }

    [TestMethod]
    [DataRow(false, false, DropZoneState.Done)]
    [DataRow(true, false, DropZoneState.Failed)]
    [DataRow(false, true, DropZoneState.Failed)]
    public void WhileSomeWorkRuns_TheEndOfAnotherOneSaysNothing(bool failsFirst, bool failsLast, DropZoneState expected)
    {
        var works = new[] { new TaskCompletionSource(), new TaskCompletionSource(), new TaskCompletionSource() };
        var next = 0;
        var zone = new DropZone("Drop here").TakeFiles(_ => works[next++].Task).Take(static (Thing _) => { });
        using var app = Show(zone, new TextBlock("thing").Drag(static () => new DragData(new Thing())));
        for (var i = 0; i < 3; i++)
        {
            app.System.Drag.MoveTo(app.Find<DropZone>());
            app.System.Drag.Drop("/tmp/a");
        }

        app.Find(Role.Text, "Adding 3");
        works[0].SetCanceled();
        End(works[2], failsFirst);
        app.Advance(TimeSpan.FromMilliseconds(50));
        Assert.AreEqual(DropZoneState.Working, zone.State);

        // Something that is done at once does not end the work of the others.
        app.Find(Role.Text, "thing").DragTo(app.Find<DropZone>());
        Assert.AreEqual(DropZoneState.Working, zone.State);
        app.Advance(TimeSpan.FromSeconds(3));
        Assert.AreEqual(DropZoneState.Working, zone.State);

        End(works[1], failsLast);
        app.WaitUntil(() => zone.State != DropZoneState.Working);
        Assert.AreEqual(expected, zone.State);
        app.Find(Role.Text, expected == DropZoneState.Done ? "3 added" : "Broken");

        static void End(TaskCompletionSource work, bool fails)
        {
            if (fails)
            {
                work.SetException(new IOException("Broken"));
            }
            else
            {
                work.SetResult();
            }
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnExceptionOfTheApp_IsShown_AndStaysUntilTheNextDrop(bool withDialog)
    {
        var fails = true;
        var zone = new DropZone("Drop here").TakeFiles((FileList _) => { if (fails) { throw new IOException("The disk is full"); } });
        using var app = Show(zone, Files(DropEffect.Move, "/tmp/a.png"));
        if (withDialog)
        {
            app.Find(Role.Button, "Choose files…").Click();
            app.System.Dialogs.Answer("/tmp/a.png");
            app.WaitUntil(() => zone.State == DropZoneState.Failed);
        }
        else
        {
            app.Find(Role.Text, "files").DragTo(app.Find<DropZone>());
            Assert.AreEqual("ended None", string.Join('|', _said));
        }

        Assert.AreEqual(DropZoneState.Failed, zone.State);

        // A drag that ends without a drop changes nothing of it.
        app.System.Drag.MoveTo(app.Find<DropZone>());
        Assert.AreEqual(DropZoneState.Over, zone.State);
        app.System.Drag.Leave();
        Assert.AreEqual(DropZoneState.Failed, zone.State);
        app.Find(Role.Text, "The disk is full");

        fails = false;
        app.System.Drag.MoveTo(app.Find<DropZone>());
        app.System.Drag.Drop("/tmp/a.png");
        Assert.AreEqual(DropZoneState.Done, zone.State);
        app.Advance(TimeSpan.FromSeconds(3));
        Assert.AreEqual(DropZoneState.Rest, zone.State);
    }

    [TestMethod]
    public void AZoneThatHasGone_TakesNothingFromItsDialog()
    {
        var zone = new DropZone("Drop here").TakeFiles((FileList files) => _said.Add(files[0].Name));
        using var app = Show(zone);
        app.Find(Role.Button, "Choose files…").Click();
        app.Run(() => app.Window.Content = new TextBlock("Other"));
        app.System.Dialogs.Answer("/tmp/a.png");
        app.Turn();
        Assert.IsEmpty(_said);
    }

    [TestMethod]
    public void WhereNothingHasCome_NoOtherRowIsMarked()
    {
        var items = new BindableList<string>(["a", "b"]);
        var list = new ListView<string, string>(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value), ItemText = static item => item };
        var zone = new DropZone("Drop here") { ShowsContent = true, Content = list }.Take(static (Thing _) => { }).Take((string text) => items.Add(text));
        using var app = Show(zone, new TextBlock("thing").Drag(static () => new DragData(new Thing())), new TextBlock("c").Drag(static () => new DragData("c")));
        app.Find(Role.Text, "thing").DragTo(app.Find<DropZone>());
        app.FinishMotion();
        Assert.IsEmpty(list.Rows.Children.ToArray().OfType<RowSlot>());
        app.Find(Role.Text, "c").DragTo(app.Find<DropZone>());
        Assert.HasCount(1, list.Rows.Children.ToArray().OfType<RowSlot>().ToArray());
    }

    private TextBlock Files(DropEffect allowed, params string[] paths) => new TextBlock("files").Drag(() => new DragData(new FileList(paths)) { Allowed = allowed, Ended = effect => _said.Add($"ended {effect}") });

    private static TestApplication Show(params Visual[] visuals)
        => new(() => new Window("Test") { Width = 480, Height = 320, Content = new HStack(visuals) { Spacing = 16 } });

    private sealed class Thing;
}
