// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive.Inspection;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The log and the details never tell a secret, by whatever way it gets there.</summary>
[TestClass]
public sealed partial class ChangeLogSecretTests
{
    /// <summary>How a password gets into the field.</summary>
    public enum Way
    {
        /// <summary>The property of the control is written.</summary>
        Property,

        /// <summary>The property follows a <c>State</c>, and the <c>State</c> is written.</summary>
        BoundState,

        /// <summary>The same, and the user writes through the property.</summary>
        ThroughTheProperty,

        /// <summary>The property follows a property of an object of the app.</summary>
        Model,

        /// <summary>The property follows a function.</summary>
        Computed,

        /// <summary>The property follows a function that has read another one.</summary>
        ChainOfComputed,

        /// <summary>The layout of the control reads a <c>State</c>, and no property follows it.</summary>
        Reader,

        /// <summary>A text in the control follows a <c>State</c>.</summary>
        ContentOfTheControl,

        /// <summary>A tool overrides the property, and the app writes meanwhile.</summary>
        Override,
    }

    [TestMethod]
    [DataRow(Way.Property)]
    [DataRow(Way.BoundState)]
    [DataRow(Way.ThroughTheProperty)]
    [DataRow(Way.Model)]
    [DataRow(Way.Computed)]
    [DataRow(Way.ChainOfComputed)]
    [DataRow(Way.Reader)]
    [DataRow(Way.ContentOfTheControl)]
    [DataRow(Way.Override)]
    public void ASecret_IsNeverInTheLog(Way way)
    {
        var state = new State<string?>("hunter0") { Name = "text" };
        var model = new Account { Password = "hunter0", Host = "melody" };
        PropertyOverride? change = null;
        var field = new PasswordField();
        Action<string> write = value => state.Value = value;
        switch (way)
        {
            case Way.Property:
                field.Text = "hunter0";
                write = value => field.Text = value;
                break;
            case Way.BoundState:
                field.Bind.Text.BindTo(state);
                break;
            case Way.ThroughTheProperty:
                field.Bind.Text.BindTo(state);
                write = value => field.Text = value;
                break;
            case Way.Model:
                field.Bind.Text.BindTo(model.Bind.Password);
                write = value => model.Password = value;
                break;
            case Way.Computed:
                field.Bind.Text.BindTo(new Computed<string?>(() => state.Value + "!"));
                break;
            case Way.ChainOfComputed:
                var inner = new Computed<string?>(() => state.Value + "?");
                field.Bind.Text.BindTo(new Computed<string?>(() => inner.Value + "!"));
                break;
            case Way.Reader:
                field.Read = () => state.Value;
                break;
            case Way.ContentOfTheControl:
                field.Content = new TextBlock(() => $"{state.Value}");
                break;
            case Way.Override:
                field.Bind.Text.BindTo(state);
                change = ReactiveInspector.Override(field.Bind.Text, "hunter0");
                write = value => field.Text = value;
                break;
        }

        // The first label shows the host, so not everything of the object is a secret. The others show the secret openly, and the log does not.
        var upper = new Computed<string?>(() => state.Value?.ToUpperInvariant());
        using var app = new TestApplication(() => new Window("Test")
        {
            Content = new VStack(new TextBlock(() => $"{model.Host}"), new TextBlock(() => $"{model.Password}"), new TextBlock(() => $"{upper.Value}"), field),
        });
        using var listening = app.Inspector.Changes.Listen();
        write("hunter1");

        // Two writes before the next frame: the second one wakes nothing.
        write("hunter2");
        app.Turn();
        write("hunter3");
        model.Host = "music";
        app.Turn();
        change?.Restore();
        app.Turn();
        Check(app);
        Assert.Contains("music", app.Inspector.Changes.ToString());

        // The field goes, and what it has followed is still a secret.
        ((VStack)app.Window.Content!).Remove(field);
        write("hunter4");
        app.Turn();
        Check(app);

        static void Check(TestApplication app)
        {
            Assert.DoesNotContain("hunter", app.Inspector.Changes.ToString(), StringComparison.OrdinalIgnoreCase);
            foreach (var entry in app.Inspector.Changes.GetEntries())
            {
                Assert.DoesNotContain("hunter", $"{entry.Subject} {entry.Name} {entry.OldValue} {entry.NewValue} {entry}");
            }
        }
    }

    [TestMethod]
    public void ASecretThatComesLater_IsTakenOutOfTheLog()
    {
        var state = new State<string?>("a");
        var panel = new VStack(new TextBlock(() => $"It is {state.Value}"));
        using var app = new TestApplication(() => new Window("Test") { Content = panel });
        using var listening = app.Inspector.Changes.Listen();

        // Nobody can know yet what it is.
        state.Value = "hunter2";
        app.Turn();
        var field = new PasswordField();
        field.Bind.Text.BindTo(state);
        panel.Add(field);
        app.Turn();
        Assert.DoesNotContain("hunter", app.Inspector.Changes.ToString());
    }

    [TestMethod]
    public void KeysOfASecret_AreNotTold()
    {
        var state = new State<int>(0);
        var field = new PasswordField { Typed = () => state.Value++ };
        using var app = new TestApplication(() => new Window("Test") { Content = field });
        field.Focus();
        using var listening = app.Inspector.Changes.Listen();
        app.PressKey(Key.Q);
        var log = app.Inspector.Changes.ToString();
        Assert.Contains("KeyDown on PasswordField", log);
        Assert.DoesNotContain("KeyDown Q", log);
    }

    [TestMethod]
    public void Details_DoNotTellTheSecretOfAnother()
    {
        var state = new State<string?>("hunter2");
        var field = new PasswordField();
        field.Bind.Text.BindTo(state);
        var follows = new TextBlock().Text(new Computed<string?>(() => state.Value));
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(field, follows) });
        var details = app.Inspector.GetDetails(app.Inspector.GetNode(follows))!;
        var text = details.Properties.Single(static property => property.Name == "Text");
        Assert.IsTrue(text.IsSecret);
        Assert.IsNull(text.Value);
        Assert.IsTrue(text.Origin!.IsSecret);
        Assert.DoesNotContain("hunter", text.Origin.ToString());
        Assert.DoesNotContain("hunter", string.Join("\n", details.Reads.SelectMany(static run => run.Reads).Select(static read => read.ToString())));
    }

    /// <summary>An object of the app.</summary>
    private sealed partial class Account
    {
        [Bindable]
        public partial string? Password { get; set; }

        [Bindable]
        public partial string? Host { get; set; }
    }

    private sealed partial class PasswordField : Visual
    {
        [Bindable]
        public partial string? Text { get; set; }

        [Bindable]
        public partial Func<string?>? Read { get; set; }

        public Action? Typed { get; set; }

        public Visual Content
        {
            set => AddChild(value);
        }

        protected internal override bool IsFocusable => true;

        protected internal override void OnKeyDown(ref KeyEvent e) => Typed?.Invoke();

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            context.MeasureChildren(context.Constraints, TextKind.Body);
            return new(new SizeF64(((Text?.Length ?? 0) + (Read?.Invoke()?.Length ?? 0)) * 8, 20));
        }

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.Value, semantics.IsSecret) = (Role.PasswordBox, Text, true);
    }
}
