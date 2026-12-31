// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a person, a tool and the tasks of an app do with the windows of an area.</summary>
[TestClass]
public sealed class WindowCommandsTests
{
    private readonly WindowArea _area = new();

    [TestMethod]
    public void NextAndPrevious_GoAround_InTheOrderOfOpening()
    {
        using var app = Start();
        var commands = new WindowCommands(_area);
        Assert.IsFalse(Read(app, () => commands.Next.IsEnabled || commands.Close.IsEnabled || commands.CloseAll.IsEnabled || commands.Tile.IsEnabled));
        var (a, b, c) = (Open(app, "A"), Open(app, "B"), Open(app, "C"));
        Assert.IsTrue(Read(app, () => commands.All.All(static command => command.IsEnabled)));
        app.Run(_area.ActivateNext);
        Assert.AreSame(a, _area.ActiveWindow);
        app.Run(_area.ActivatePrevious);
        Assert.AreSame(c, _area.ActiveWindow);
        app.Run(() => b.State = WindowState.Hidden);
        app.Run(_area.ActivatePrevious);
        Assert.AreSame(a, _area.ActiveWindow, "One that is put away is left out.");
        app.Run(_area.ActivateNext);
        Assert.AreSame(c, _area.ActiveWindow);
    }

    [TestMethod]
    [DataRow(KeyboardStyle.Mac, KeyModifiers.Control)]
    [DataRow(KeyboardStyle.Linux, KeyModifiers.Alt)]
    public void TheMenuOfAWindow_HasAKeyThatWritesNothing(KeyboardStyle style, KeyModifiers modifiers)
    {
        using var app = Start(options: new TestOptions { KeyboardStyle = style });
        var box = new TextBox();
        Open(app, "A", box);
        app.Run(() => box.Focus());
        app.PressKey(Key.Minus, modifiers == KeyModifiers.Alt ? KeyModifiers.Control : KeyModifiers.Alt);
        Assert.IsFalse(app.Exists(Role.MenuItem, "Move"));
        app.PressKey(Key.Minus, modifiers);
        Assert.IsTrue(app.Exists(Role.MenuItem, "Move"));
    }

    [TestMethod]
    public void CloseAll_KeepsAll_WhenOneSaysNo()
    {
        using var app = Start();
        var (a, b) = (Open(app, "A"), Open(app, "B"));
        var log = new List<string>();
        var saysNo = true;
        a.Closing += e =>
        {
            log.Add("A?");
            e.IsCanceled = saysNo;
            return default;
        };
        b.Closing += async e =>
        {
            await Task.Yield();
            log.Add("B?");
        };
        a.Closed += (_, _) => log.Add("A");
        b.Closed += (_, _) => log.Add("B");
        Assert.IsFalse(CloseAll());
        CollectionAssert.AreEqual(new[] { "B?", "A?" }, log);
        Assert.HasCount(2, _area.Windows);

        (saysNo, _) = (false, 0);
        log.Clear();
        Assert.IsTrue(CloseAll());
        CollectionAssert.AreEqual(new[] { "B?", "A?", "B", "A" }, log);
        Assert.IsEmpty(_area.Windows);
        Assert.IsTrue(CloseAll(), "There is nothing to ask.");

        bool CloseAll()
        {
            Task<bool>? closing = null;
            app.Run(() => closing = _area.CloseAllAsync());
            app.Turn();
            Assert.IsTrue(closing!.IsCompletedSuccessfully);
            return closing.Result;
        }
    }

    [TestMethod]
    public void ATool_SeesWhichWindowLiesOverAControl()
    {
        var behind = new Button("Behind");
        using var app = Start(behind);
        var low = new Button("Low");
        var first = Open(app, "First", low);
        var second = Open(app, "Second");
        app.Run(() => _area.SetPlace(first, RectF64.FromSize(20, 20, 200, 120)));
        app.Run(() => _area.SetPlace(second, RectF64.FromSize(260, 20, 200, 120)));
        Assert.AreEqual(app.Inspector.GetNode(second), GetOver(behind), "Both lie over it, and this one is in front.");
        Assert.AreEqual(default, GetOver(low));
        app.Run(() => _area.SetPlace(second, RectF64.FromSize(20, 20, 200, 120)));
        Assert.AreEqual(app.Inspector.GetNode(second), GetOver(low));
        Assert.AreEqual(app.Inspector.GetNode(second), GetOver(behind));
        app.Run(first.Activate);
        Assert.AreEqual(app.Inspector.GetNode(first), GetOver(behind));
        Assert.AreEqual(default, GetOver(low));

        NodeRef GetOver(Visual visual) => app.Inspector.GetDetails(app.Inspector.GetNode(visual))!.CoveredBy;
    }

    [TestMethod]
    public void AModalWindow_SaysSo()
    {
        using var app = Start();
        var owner = Open(app, "Letter");
        app.Run(() => _area.Show(new Window("Print") { Owner = owner, IsModal = true, Width = 100, Height = 80 }));
        Assert.AreEqual(SemanticStates.Modal, app.Find(Role.Window, "Print").Node.States & SemanticStates.Modal);
        Assert.AreEqual(SemanticStates.None, app.Find(Role.Window, "Letter").Node.States & SemanticStates.Modal);
    }

    [TestMethod]
    public void ATask_BelongsToTheInnerWindow_AndTheOneAroundShowsHowFarItIs()
    {
        using var app = Start();
        var button = new Button("Copy");
        var window = Open(app, "Copy", button);
        var end = new TaskCompletionSource();
        BackgroundTask task = null!;
        app.Run(() => task = BackgroundTask.Start(button, "Copy", async work =>
        {
            work.Report(.5);
            await end.Task.WaitAsync(work.CancellationToken);
        }));
        app.WaitUntil(() => app.FindWindow("Around").Progress == new WindowProgress(WindowProgressKind.Known, .5));

        // It goes along to the screen, and nobody asks.
        app.Run(() => app.Application.Show(window));
        app.Turn();
        Assert.AreEqual(new WindowProgress(WindowProgressKind.Known, .5), app.FindWindow("Copy").Progress);
        Assert.AreEqual(default, app.FindWindow("Around").Progress);
        Assert.AreEqual(BackgroundTaskState.Running, Read(app, () => task.State));
        app.Run(() => _area.Show(window));
        app.Turn();
        Assert.AreEqual(new WindowProgress(WindowProgressKind.Known, .5), app.FindWindow("Around").Progress);
        app.Run(window.RequestClose);
        Assert.IsTrue(window.IsOpen, "It asks first.");
        app.Find(Role.Button, UIStrings.English.StopAndClose).Click();
        app.WaitUntil(() => !window.IsOpen);
        app.WaitUntil(() => app.FindWindow("Around").Progress == default);
    }

    private TestApplication Start(Visual? behind = null, TestOptions? options = null)
    {
        _area.Content = behind;
        return new TestApplication(() => new Window("Around") { Width = 600, Height = 400, TitleBar = null, Content = _area }, options ?? new TestOptions());
    }

    private Window Open(TestApplication app, string title, Visual? content = null)
    {
        var window = new Window(title) { Width = 200, Height = 120, Content = content };
        app.Run(() => _area.Show(window));
        return window;
    }

    private static T Read<T>(TestApplication app, Func<T> read)
    {
        T value = default!;
        app.Run(() => value = read());
        return value;
    }
}
