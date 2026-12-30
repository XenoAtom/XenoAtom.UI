// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Tabs that change while somebody holds one, is asked about one, or looks at the list of all.</summary>
[TestClass]
public sealed class TabViewEdgeTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Escape_BringsATabBack_WhenTheKeyboardIsInItsContent(bool isButton)
    {
        var view = CreateView("One", "Two", "Three");
        if (isButton)
        {
            view.Tabs[0].Content = new Button("Inside");
        }

        using var app = Show(view);
        var start = new RectF64(view.Tabs[0].GetPositionInWindow(), view.Tabs[0].Size).Center;
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = start, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.MovePointer(new PointF64(start.X + 300, start.Y));
        Assert.IsTrue(view.Tabs[2].Content!.IsFocused);
        Assert.AreEqual("Two Three One", GetNames(view));
        app.PressKey(Key.Escape);
        Assert.AreEqual("One Two Three", GetNames(view));
        Assert.IsTrue(view.Tabs[0].Content!.IsFocused);
        app.MovePointer(new PointF64(start.X + 200, start.Y));
        Assert.AreEqual("One Two Three", GetNames(view));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnAnswer_IsOnlyForTheTabAsItWasAsked(bool asksAgain)
    {
        var answers = new List<TaskCompletionSource>();
        var view = CreateView("One", "Two");
        var tab = view.Tabs[0];
        tab.Closing += async _ =>
        {
            answers.Add(new TaskCompletionSource());
            await answers[^1].Task;
        };
        using var app = Show(view);
        app.Run(tab.RequestClose);
        app.Run(() =>
        {
            view.Remove(tab);
            view.Add(tab);
        });
        if (asksAgain)
        {
            // The app has it again, so somebody can want to close it again.
            app.Run(tab.RequestClose);
            Assert.HasCount(2, answers);
        }

        answers[0].SetResult();
        app.Turn();
        app.Turn();
        Assert.AreEqual("Two One", GetNames(view));
        if (asksAgain)
        {
            app.Run(tab.RequestClose);
            Assert.HasCount(2, answers, "The second question is still open.");
            answers[1].SetResult();
            app.WaitUntil(() => view.Tabs.Count == 1);
        }
    }

    [TestMethod]
    public void TheListOfAll_DoesNotOpenATabThatIsHiddenMeanwhile()
    {
        var view = CreateView([.. Enumerable.Range(1, 9).Select(static i => $"Document {i}")]);
        using var app = Show(view, 250);
        app.Find(Role.Button, "All tabs").Click();
        app.Turn();
        view.Tabs[7].IsVisible = false;
        app.Turn();
        Assert.IsFalse(app.Find(Role.MenuItem, "Document 8").IsEnabled);
        view.Remove(view.Tabs[6]);
        app.Turn();
        Assert.IsFalse(app.Exists(Role.MenuItem, "Document 7"));
        app.Find(Role.MenuItem, "Document 9").Click();
        Assert.AreEqual("Document 9", view.SelectedTab!.Text);
    }

    [TestMethod]
    public void ARemovedTab_IsNotKeptByTheListOfAll()
    {
        var view = CreateView([.. Enumerable.Range(1, 9).Select(static i => $"Document {i}")]);
        using var app = Show(view, 250);
        app.Find(Role.Button, "All tabs").Click();
        app.Turn();
        app.PressKey(Key.Escape);
        app.FinishMotion();
        var tab = Remove(view);
        app.FinishMotion();
        app.Turn();
        for (var i = 0; i < 10 && tab.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            app.Run(app.Window.InvalidateScene);
        }

        Assert.IsFalse(tab.IsAlive);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference Remove(TabView view)
        {
            var tab = view.Tabs[5];
            view.Remove(tab);
            return new WeakReference(tab);
        }
    }

    [TestMethod]
    public void ARemovedTab_DropsAContentThatItDoesNotKeep()
    {
        var made = 0;
        var tab = new Tab("One", () => new TextBlock($"{++made}")) { KeepsContent = false };
        var view = new TabView(tab, new Tab("Two", new TextBlock("Two")));
        using var app = Show(view);
        Assert.AreEqual(1, made);
        app.Run(() => view.Remove(tab));
        Assert.IsNull(tab.Content);
        app.Run(() =>
        {
            view.Add(tab);
            view.SelectedTab = tab;
        });
        Assert.AreEqual(2, made);
    }

    private static string GetNames(TabView view) => string.Join(' ', view.Tabs.Select(static tab => tab.Text));

    private static TabView CreateView(params string[] names)
    {
        var view = new TabView();
        foreach (var name in names)
        {
            view.Add(new Tab(name, new TextBox { Name = $"Text of {name}" }));
        }

        return view;
    }

    private static TestApplication Show(TabView view, double width = 580)
    {
        view.Width = width;
        return new TestApplication(() => new Window("Test") { Width = 600, Height = 400, Content = new VStack(view) });
    }
}
