// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the framework gives to a bridge to the screen readers of a system.</summary>
[TestClass]
public class ScreenReaderTests
{
    [TestMethod]
    public void AWindow_IsConnectedUntilItCloses()
    {
        var bridge = new Bridge();
        using var app = Create(bridge, static () => new Button("Go"));
        var connection = bridge.Connections.Single();
        Assert.IsFalse(connection.HasEnded);
        Assert.AreEqual(0, app.Inspector.Semantics.RunCount, "Nobody reads yet.");

        app.Application.Show(new Window("Second"));
        app.Turn();
        Assert.HasCount(2, bridge.Connections);
        app.Application.Windows[1].Close();
        app.Turn();
        Assert.IsTrue(bridge.Connections[1].HasEnded);
        Assert.IsFalse(connection.HasEnded);
    }

    [TestMethod]
    public void AReader_GetsTheTreeAndThenTheChanges()
    {
        var bridge = new Bridge();
        var name = new State<string>("a");
        using var app = Create(bridge, () => new Button("Go").Name(() => name.Value));
        var connection = bridge.Connections.Single();
        connection.Read();
        app.Turn();
        Assert.IsTrue(connection.Updates.Single().IsWhole);
        Assert.AreEqual("a", connection.Find(Role.Button).Name);

        name.Value = "b";
        app.Turn();
        Assert.IsFalse(connection.Updates[^1].IsWhole);
        Assert.AreEqual("b", connection.Find(Role.Button).Name);

        connection.Stop();
        app.Turn();
        Assert.AreEqual(0, app.Inspector.Semantics.RunCount);
        var count = connection.Updates.Count;
        name.Value = "c";
        app.Turn();
        Assert.HasCount(count, connection.Updates);
    }

    [TestMethod]
    public void AReader_GetsOnlyItsWindow()
    {
        var bridge = new Bridge();
        var name = new State<string>("a");
        using var app = Create(bridge, () => new Button("Go"));
        app.Application.Show(new Window("Second") { Content = new CheckBox("Check").Name(() => name.Value) });
        app.Turn();
        bridge.Connections[0].Read();
        bridge.Connections[1].Read();
        app.Turn();
        name.Value = "b";
        app.Turn();
        Assert.HasCount(1, bridge.Connections[0].Updates);
        Assert.HasCount(2, bridge.Connections[1].Updates);
        Assert.AreEqual("b", bridge.Connections[1].Find(Role.CheckBox).Name);
    }

    [TestMethod]
    public void AReaderThatFails_EndsAndTheAppGoesOn()
    {
        var bridge = new Bridge();
        var name = new State<string>("a");
        using var app = Create(bridge, () => new Button("Go").Name(() => name.Value));
        var failures = new List<Exception>();
        app.Application.Failed += failures.Add;
        var connection = bridge.Connections.Single();
        connection.Fails = true;
        connection.Read();
        app.Turn();
        app.Turn();
        Assert.HasCount(1, failures);
        Assert.AreEqual(0, app.Inspector.Semantics.RunCount);
        name.Value = "b";
        app.Turn();
        Assert.HasCount(1, failures);
    }

    [TestMethod]
    public void AClick_DoesWhatTheControlIsFor()
    {
        var bridge = new Bridge();
        var presses = 0;
        var isChecked = new State<bool>(false);
        var number = new State<double>(1);
        using var app = Create(bridge, () => new VStack(new Button("Go").Click(() => presses++), new CheckBox("Check").IsOn(isChecked), new Slider(number) { Maximum = 10 }));
        var connection = bridge.Connections.Single();
        connection.Read();
        app.Turn();
        const SemanticActions Click = SemanticActions.Press | SemanticActions.Toggle | SemanticActions.Select | SemanticActions.Focus;
        connection.Perform(Role.Button, Click);
        connection.Perform(Role.CheckBox, Click);
        connection.Perform(Role.Slider, SemanticActions.SetValue, "4");

        // Neither of them fails the app: the button has no value, and a value belongs to the action.
        connection.Perform(Role.Button, SemanticActions.SetValue, "4");
        connection.Perform(Role.Slider, SemanticActions.SetValue);
        app.Turn();
        Assert.AreEqual(1, presses);
        Assert.IsTrue(isChecked.Value);
        Assert.AreEqual(4, number.Value);

        connection.Perform(Role.Slider, Click);
        app.Turn();
        Assert.AreEqual(Role.Slider, connection.Tree.TryGet(connection.Tree.Window.Focus.Number, out var focus) ? focus.Role : Role.None);
    }

    [TestMethod]
    public void AnActionThatComesTooLate_DoesNothing()
    {
        var bridge = new Bridge();
        var presses = 0;
        var panel = new VStack(new Button("Go").Click(() => presses++));
        Connection connection;
        NodeRef target;
        using (var app = Create(bridge, () => panel))
        {
            connection = bridge.Connections.Single();
            connection.Read();
            app.Turn();
            target = connection.Find(Role.Button).Target;
            panel.Remove(panel.Children[0]);
            connection.Semantics.Perform(target, SemanticActions.Press, value: null, ActionOrigin.ScreenReader);
            app.Turn();
        }

        Assert.IsTrue(connection.HasEnded);
        connection.Semantics.Perform(target, SemanticActions.Press, value: null, ActionOrigin.ScreenReader);
        connection.Semantics.SelectText(target, default);
        connection.Semantics.Read(static _ => Assert.Fail("The app has ended.")).Dispose();
        Assert.AreEqual(0, presses);
    }

    [TestMethod]
    public void AField_HasTheCaretWhereTheReaderWants()
    {
        var bridge = new Bridge();
        using var app = Create(bridge, static () => new TextBox { Text = "one two" });
        var connection = bridge.Connections.Single();
        connection.Read();
        app.Application.Windows[0].Content!.Focus();
        app.Turn();
        connection.Select(new SemanticSelection(4, 3) { IsBackward = true });
        app.Turn();
        Assert.AreEqual(new SemanticSelection(4, 3) { IsBackward = true }, connection.Find(Role.TextBox).Selection);
        connection.Select(new SemanticSelection(5, int.MaxValue));
        app.Turn();
        Assert.AreEqual(new SemanticSelection(5, 2), connection.Find(Role.TextBox).Selection);
        connection.Select(new SemanticSelection(-3, 0));
        app.Turn();
        Assert.AreEqual(new SemanticSelection(0, 0), connection.Find(Role.TextBox).Selection);
    }

    [TestMethod]
    public void AnAnnouncement_ComesOnce()
    {
        var bridge = new Bridge();
        using var app = Create(bridge, static () => new Button("Go"));
        var window = app.Application.Windows[0];
        window.Announce("Nobody listens");
        var connection = bridge.Connections.Single();
        connection.Read();
        app.Turn();
        window.Announce("Saved");
        window.Announce("Lost", isUrgent: true);
        app.Turn();
        app.Turn();
        CollectionAssert.AreEqual(new SemanticAnnouncement[] { new("Saved", false), new("Lost", true) }, connection.Updates.SelectMany(static update => update.Announcements).ToArray());
        Assert.IsFalse(connection.Updates[^1].IsWhole);
        Assert.ThrowsExactly<ArgumentException>(() => window.Announce(" "));
        new Window("Closed").Announce("Nobody hears it");
    }

    [TestMethod]
    public void AWindow_TellsWhetherItIsActive()
    {
        var bridge = new Bridge();
        using var app = Create(bridge, static () => new Button("Go"));
        var connection = bridge.Connections.Single();
        app.ChangeState(WindowState.Active);
        app.Turn();
        Assert.IsTrue(connection.IsActive);
        app.ChangeState(WindowState.None);
        app.Turn();
        Assert.IsFalse(connection.IsActive);
    }

    private static TestApplication Create(Bridge bridge, Func<Visual> content) => new(() => new Window("Test") { Content = content() }, new TestOptions { ScreenReaders = bridge });

    private sealed class Bridge : IScreenReaderBridge
    {
        public List<Connection> Connections { get; } = [];

        public IScreenReaderWindow Connect(in NativeWindow window, IWindowSemantics semantics)
        {
            var connection = new Connection(semantics);
            Connections.Add(connection);
            return connection;
        }
    }

    private sealed class Connection(IWindowSemantics semantics) : IScreenReaderWindow
    {
        private IDisposable? _reading;

        public IWindowSemantics Semantics => semantics;

        public SemanticTree Tree { get; } = new();

        public List<SemanticUpdate> Updates { get; } = [];

        public bool Fails { get; set; }

        public bool IsActive { get; private set; }

        public bool HasEnded { get; private set; }

        public void Read() => _reading = semantics.Read(update =>
        {
            if (Fails)
            {
                throw new InvalidOperationException("The bridge has failed.");
            }

            Updates.Add(update);
            Tree.Apply(update);
        });

        public void Stop() => _reading?.Dispose();

        public UINode Find(Role role) => Tree.ToSnapshot().Nodes.Single(node => node.Role == role);

        public void Perform(Role role, SemanticActions actions, string? value = null) => semantics.Perform(Find(role).Target, actions, value, ActionOrigin.ScreenReader);

        public void Select(SemanticSelection selection) => semantics.SelectText(Find(Role.TextBox).Target, selection);

        public void SetActive(bool isActive) => IsActive = isActive;

        public void SetPlace(RectF64 frame, RectF64 content)
        {
        }

        public void Dispose()
        {
            Stop();
            HasEnded = true;
        }
    }
}
