// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class SemanticUpdatesTests
{
    [TestMethod]
    public void TheFirstUpdate_IsTheWholeTree()
    {
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack("a", new Button("Go")) });
        var updates = new List<SemanticUpdate>();
        using var listening = app.Inspector.Semantics.Listen(updates.Add);
        Assert.HasCount(1, updates);
        Assert.IsTrue(updates[0].IsWhole);
        Assert.AreEqual(app.Window.GetSemanticTree().ToString(), Apply(updates).ToSnapshot().ToString());
        Assert.HasCount(1, updates[0].Children, "Only the window has nodes in it.");
        Assert.AreEqual(updates[0].Window.Target, updates[0].Window.Focus);
    }

    [TestMethod]
    public void AValue_IsOneNode()
    {
        var count = new State<int>(0);
        var text = new TextBlock(() => $"Count {count.Value}");
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(new Button("Go").Click(() => count.Value++), text) });
        var updates = new List<SemanticUpdate>();
        using var listening = app.Inspector.Semantics.Listen(updates.Add);
        updates.Clear();
        app.Find(Role.Button).Click();
        updates.RemoveAll(static update => update.Nodes.All(static node => node.Role == Role.Button));
        Assert.HasCount(1, updates);
        Assert.AreEqual("Count 1", updates[0].Nodes.Single(static node => node.Role == Role.Text).Name);
        Assert.IsEmpty(updates[0].Children);
        Assert.IsEmpty(updates[0].Removed);
    }

    [TestMethod]
    public void AMove_IsOneNode()
    {
        var margin = new State<double>(0);
        var group = new Group("Around", new VStack([.. Enumerable.Range(0, 20).Select(static index => (Visual)new Button($"{index}"))]));
        using var app = new TestApplication(() => new Window("Test") { Content = group.Margin(() => new InsetsF64(margin.Value, 0, 0, 0)).HorizontalAlignment(HorizontalAlignment.Start) });
        var updates = new List<SemanticUpdate>();
        using var listening = app.Inspector.Semantics.Listen(updates.Add);
        updates.Clear();
        margin.Value = 10.1;
        app.Turn();
        Assert.HasCount(1, updates);
        Assert.AreEqual(app.Inspector.GetNode(group), updates[0].Nodes.Single().Target, "What is in it has the same place in it.");
    }

    [TestMethod]
    public void AnotherOrder_IsTheListOfTheParent()
    {
        var (a, b, c) = (new Button("a"), new Button("b"), new Button("c"));
        var panel = new VStack(a, b, c);
        using var app = new TestApplication(() => new Window("Test") { Content = panel });
        var updates = new List<SemanticUpdate>();
        using var listening = app.Inspector.Semantics.Listen(updates.Add);
        var (first, second, third) = (GetNumber(a), GetNumber(b), GetNumber(c));
        updates.Clear();
        panel.Remove(c);
        app.Turn();
        Assert.AreEqual(third, updates.Single().Removed.Single().Number);
        CollectionAssert.AreEqual(new[] { first, second }, updates[0].Children.Single().Nodes);
        Assert.IsEmpty(updates[0].Nodes);

        updates.Clear();
        panel.Insert(0, c);
        app.Turn();
        CollectionAssert.AreEqual(new[] { third, first, second }, updates.Single().Children.Single().Nodes);
        Assert.AreEqual(1, updates[0].Nodes.Single(node => node.Number == third).Target.Version, "It has left the window once.");

        int GetNumber(Visual visual) => app.Inspector.GetNode(visual).Number;
    }

    [TestMethod]
    public void TheFocus_IsInTheTree()
    {
        var field = new TextBox { Name = "Host" };
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(field, new Button("Go")) });
        var updates = new List<SemanticUpdate>();
        using var listening = app.Inspector.Semantics.Listen(updates.Add);
        field.Focus();
        app.Turn();
        Assert.AreEqual(app.Inspector.GetNode(field), updates[^1].Window.Focus);
        app.Type("ab");
        var node = updates[^1].Nodes.Single(static node => node.Role == Role.TextBox);
        Assert.AreEqual("ab", node.Value);
        Assert.AreEqual(new SemanticSelection(2, 0), node.Selection);
        app.PressKey(Key.Left);
        Assert.AreEqual(new SemanticSelection(1, 0), updates[^1].Nodes.Single(static node => node.Role == Role.TextBox).Selection);
    }

    [TestMethod]
    public void Windows_ComeAndGo()
    {
        using var app = new TestApplication(static () => new Window("First") { Content = "a" });
        var updates = new List<SemanticUpdate>();
        using var listening = app.Inspector.Semantics.Listen(updates.Add);
        updates.Clear();
        var second = new Window("Second") { Content = "b" };
        app.Application.Show(second);
        app.Turn();
        Assert.IsTrue(updates[0].IsWhole);
        var target = app.Inspector.GetNode(second);
        Assert.AreEqual(target, updates[0].Window.Target);
        updates.Clear();
        second.Close();
        app.Turn();
        var closed = updates.Single();
        Assert.IsTrue(closed.IsClosed);
        Assert.AreEqual(target, closed.Window.Target);
        Assert.IsEmpty(closed.Nodes);
        app.Application.Show(second);
        app.Turn();
        Assert.IsTrue(updates[^1].IsWhole);
    }

    [TestMethod]
    public void AWindowThatIsClosedAndOpenedInOneTurn_IsWhole()
    {
        using var app = new TestApplication(static () => new Window("First") { Content = "a" });
        var second = new Window("Second") { Content = "b" };
        app.Application.Show(second);
        app.Turn();
        var updates = new List<SemanticUpdate>();
        using var listening = app.Inspector.Semantics.Listen(updates.Add);
        updates.Clear();
        second.Close();
        app.Application.Show(second);
        app.Turn();
        Assert.IsTrue(updates.Single(update => update.Window.Target == app.Inspector.GetNode(second)).IsWhole);
    }

    [TestMethod]
    public void WhoComesBack_GetsTheWholeTree()
    {
        var button = new Button("Go");
        using var app = new TestApplication(() => new Window("Test") { Content = button });
        var updates = new List<SemanticUpdate>();
        app.Inspector.Semantics.Listen(updates.Add).Dispose();
        Assert.AreEqual(0, app.Inspector.Semantics.RunCount);
        button.Name = "Other";
        app.Turn();
        Assert.HasCount(1, updates);
        using var again = app.Inspector.Semantics.Listen(updates.Add);
        Assert.IsTrue(updates[1].IsWhole);
        Assert.AreEqual("Other", updates[1].Nodes[1].Name);
    }

    [TestMethod]
    public void AReaderThatFails_GetsTheWholeTree()
    {
        var name = new State<string>("a");
        using var app = new TestApplication(() => new Window("Test") { Content = new Button("Go").Name(() => name.Value) });
        var failures = new List<Exception>();
        app.Application.Failed += failures.Add;
        var (updates, others) = (new List<SemanticUpdate>(), new List<SemanticUpdate>());
        var fails = false;
        using var listening = app.Inspector.Semantics.Listen(update =>
        {
            if (fails)
            {
                throw new InvalidOperationException("The reader has failed.");
            }

            updates.Add(update);
        });
        using var other = app.Inspector.Semantics.Listen(others.Add);
        fails = true;
        name.Value = "b";
        app.Turn();
        Assert.HasCount(1, failures);
        Assert.HasCount(1, updates);
        Assert.HasCount(2, others, "The others do not suffer.");
        fails = false;
        name.Value = "c";
        app.Turn();
        Assert.IsTrue(updates[^1].IsWhole);
        Assert.IsFalse(others[^1].IsWhole);
        Assert.HasCount(1, failures);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AReaderThatFails_StillHearsOfAClosedWindow(bool closesInTheSameTurn)
    {
        var name = new State<string>("a");
        using var app = new TestApplication(() => new Window("Test") { Content = new Button("Go").Name(() => name.Value) });
        app.Application.Failed += static _ => { };
        var second = new Window("Second");
        app.Application.Show(second);
        app.Turn();
        var updates = new List<SemanticUpdate>();
        var fails = false;
        using var listening = app.Inspector.Semantics.Listen(update =>
        {
            if (fails)
            {
                throw new InvalidOperationException("The reader has failed.");
            }

            updates.Add(update);
        });
        var number = app.Inspector.GetNode(second).Number;
        fails = true;
        name.Value = "b";
        if (closesInTheSameTurn)
        {
            second.Close();
        }

        app.Turn();
        fails = false;
        second.Close();
        name.Value = "c";
        app.Turn();
        Assert.AreEqual(1, updates.Count(update => update.IsClosed && update.Window.Target.Number == number));
        Assert.IsTrue(updates[^1].IsWhole);
        Assert.AreEqual("c", Apply([updates[^1]]).ToSnapshot().Nodes.Single(static node => node.Role == Role.Button).Name);
    }

    [TestMethod]
    public void AReader_CanStopAndStartOthersAndChangeTheApp()
    {
        var name = new State<string>("a");
        using var app = new TestApplication(() => new Window("Test") { Content = new Button("Go").Name(() => name.Value) });
        IDisposable? first = null;
        var inner = new List<SemanticUpdate>();
        first = app.Inspector.Semantics.Listen(update =>
        {
            if (!update.IsWhole)
            {
                first!.Dispose();
                app.Inspector.Semantics.Listen(inner.Add);
                name.Value = "c";
            }
        });
        name.Value = "b";
        app.Turn();
        Assert.AreEqual("c", Apply(inner).ToSnapshot().Nodes[1].Name);
    }

    [TestMethod]
    public void ANewRadioButton_IsCountedByTheOthers()
    {
        var panel = new VStack(new RadioButton<int>(1, "One"));
        using var app = new TestApplication(() => new Window("Test") { Content = new RadioGroup<int>(new State<int>(1), panel) });
        var updates = new List<SemanticUpdate>();
        using var listening = app.Inspector.Semantics.Listen(updates.Add);

        // At the end it moves none of the others.
        panel.Add(new RadioButton<int>(2, "Two"));
        app.Turn();
        Assert.AreEqual(new SemanticPosition(0, 2), Apply(updates).ToSnapshot().Nodes.Single(static node => node.Name == "One").Position);
    }

    [TestMethod]
    public void AScrollViewer_LeavesTheKeyboardToANewButton()
    {
        var panel = new VStack([.. Enumerable.Range(0, 50).Select(static index => (Visual)new TextBlock($"{index}"))]);
        using var app = new TestApplication(() => new Window("Test") { Height = 200, Content = new ScrollViewer(panel) });
        var updates = new List<SemanticUpdate>();
        using var listening = app.Inspector.Semantics.Listen(updates.Add);
        Assert.AreNotEqual(SemanticActions.None, GetArea().Actions & SemanticActions.Focus);

        // The size stays the same, and only what is in it has changed.
        panel.Insert(0, new Button("Go") { Height = 0 });
        app.Turn();
        Assert.AreEqual(SemanticActions.None, GetArea().Actions & SemanticActions.Focus);

        UINode GetArea() => Apply(updates).ToSnapshot().Nodes.Single(static node => node.Role == Role.ScrollArea);
    }

    [TestMethod]
    public void AControlWhoseDescriptionFails_TellsNothing()
    {
        using var app = new TestApplication(static () => new Window("Test") { Content = new VStack(new Failing(), "b") });
        var failures = new List<Exception>();
        app.Application.Failed += failures.Add;
        var updates = new List<SemanticUpdate>();
        using var listening = app.Inspector.Semantics.Listen(updates.Add);
        app.Turn();
        Assert.AreEqual("Window \"Test\"\n  Group\n  Text \"b\"", Apply(updates).ToSnapshot().ToString());
        Assert.HasCount(1, failures);
    }

    [TestMethod]
    public void Explore_FindsAValueThatNobodyHearsOf()
    {
        var exception = Assert.ThrowsExactly<TestFailedException>(static () => TestApplication.Explore(static () => new Window("Test") { Content = new Deaf() }, seed: 1, actions: 50));
        StringAssert.Contains(exception.Message, "A screen reader was not told of a change.");
    }

    [TestMethod]
    [DoNotParallelize]
    public void ARestingApp_AllocatesNothing()
    {
        var updates = 0;
        using var app = new TestApplication(static () => new Window("Test") { Content = new VStack([.. Enumerable.Range(0, 100).Select(static index => (Visual)new Button($"{index}"))]) });
        using var listening = app.Inspector.Semantics.Listen(_ => updates++);
        updates = 0;
        for (var i = 0; i < 10; i++)
        {
            RunTurn();
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            RunTurn();
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.AreEqual(0, updates);

        void RunTurn()
        {
            app.Application.Loop.RequestTurn();
            app.Turn();
        }
    }

    [TestMethod]
    public void AfterManyReaders_NothingIsLeft()
    {
        using var app = new TestApplication(static () => new Window("Test") { Content = new VStack(new Button("a"), new TextBox { Name = "b" }) });
        var visuals = new List<WeakReference>();
        for (var i = 0; i < 100; i++)
        {
            ListenOnce(app, visuals);
        }

        app.Turn();
        Assert.AreEqual(0, app.Inspector.Semantics.RunCount);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.AreEqual(0, visuals.Count(static reader => reader.IsAlive));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ListenOnce(TestApplication app, List<WeakReference> readers)
    {
        var updates = new List<SemanticUpdate>();
        using (app.Inspector.Semantics.Listen(updates.Add))
        {
            Assert.AreNotEqual(0, app.Inspector.Semantics.RunCount);
        }

        readers.Add(new WeakReference(updates));
    }

    private static SemanticTree Apply(IEnumerable<SemanticUpdate> updates)
    {
        var tree = new SemanticTree();
        foreach (var update in updates)
        {
            tree.Apply(update);
        }

        return tree;
    }

    private sealed class Failing : Visual
    {
        protected internal override void Describe(ref Semantics semantics) => throw new InvalidOperationException("It does not know what it is.");
    }

    /// <summary>Its description reads a plain field.</summary>
    private sealed class Deaf : Visual
    {
        private int _count;

        protected internal override void Describe(ref Semantics semantics)
            => (semantics.Role, semantics.Name, semantics.Value, semantics.Actions) = (Role.Button, "Deaf", $"{_count}", SemanticActions.Press);

        protected internal override bool OnAction(in SemanticRequest request)
        {
            _count++;
            return true;
        }
    }
}
