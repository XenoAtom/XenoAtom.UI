// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.Reactive.Inspection;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Ways of a secret into the log and the details that change while the app runs.</summary>
[TestClass]
public sealed partial class ChangeLogSecretEdgeTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFunctionThatReadsAnotherValue_IsFollowedAgain(bool goesBack)
    {
        var (first, second, isSecond) = (new State<string?>("hunter1"), new State<string?>("hunter2"), new State<bool>(false));
        var field = new SecretField();
        field.Bind.Text.BindTo(new Computed<string?>(() => isSecond.Value ? second.Value : first.Value));
        using var app = Create(field);
        using var listening = app.Inspector.Changes.Listen();
        isSecond.Value = true;
        app.Turn();
        second.Value = "hunter3";
        app.Turn();
        if (goesBack)
        {
            isSecond.Value = false;
            app.Turn();
        }

        AssertHidden(app);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatASecretDraws_IsOne(bool goesBack)
    {
        var (text, other, isOther) = (new State<string?>("hunter1"), new State<string?>("hunter2"), new State<bool>(false));
        var field = new SecretField { Drawn = () => isOther.Value ? other.Value : text.Value };
        using var app = Create(field);
        using var listening = app.Inspector.Changes.Listen();
        text.Value = "hunter3";
        app.Turn();
        isOther.Value = true;
        app.Turn();
        other.Value = "hunter4";
        app.Turn();
        if (goesBack)
        {
            isOther.Value = false;
            app.Turn();
        }

        AssertHidden(app);
        AssertHidden(app, app.Window);
    }

    [TestMethod]
    public void TheSourceBehindAnOverride_IsStillOne()
    {
        var text = new State<string?>("hunter1");
        var field = new SecretField();
        field.Bind.Text.BindTo(text);
        var label = new TextBlock(() => $"{text.Value}");
        using var app = Create(field, label);
        var change = ReactiveInspector.Override(field.Bind.Text, "other");
        using var listening = app.Inspector.Changes.Listen();
        text.Value = "hunter2";
        app.Turn();
        AssertHidden(app);
        AssertHidden(app, label);
        change.Restore();
        app.Turn();
        AssertHidden(app);
    }

    [TestMethod]
    public void ALabelThatReadsTheField_IsNotTold()
    {
        var field = new SecretField { Text = "hunter1" };
        var label = new TextBlock(() => $"{field.Text}");
        using var app = Create(field, label);
        using var listening = app.Inspector.Changes.Listen();
        field.Text = "hunter2";
        app.Turn();
        AssertHidden(app);
        AssertHidden(app, label);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatALabelHasShownBefore_IsNotTold(bool isWrittenBefore)
    {
        var (text, isPublic) = (new State<string?>("hunter1"), new State<bool>(false));
        var field = new SecretField();
        field.Bind.Text.BindTo(text);
        using var app = Create(field, new TextBlock(() => isPublic.Value ? "public" : $"{text.Value}"));
        using var listening = app.Inspector.Changes.Listen();
        if (isWrittenBefore)
        {
            text.Value = "hunter2";
            app.Turn();
        }

        isPublic.Value = true;
        app.Turn();
        AssertHidden(app);

        // From then on nothing of it is a secret.
        isPublic.Value = false;
        app.Turn();
        AssertHidden(app);
    }

    [TestMethod]
    public void WhatALabelFollowedBeforeAnOverride_IsNotTold()
    {
        var text = new State<string?>("hunter1");
        var field = new SecretField();
        field.Bind.Text.BindTo(text);
        var label = new TextBlock().Text(new Computed<string?>(() => $"It is {text.Value}"));
        using var app = Create(field, label);
        using var listening = app.Inspector.Changes.Listen();
        var change = ReactiveInspector.Override(label.Bind.Text, "public");
        app.Turn();
        AssertHidden(app);
        change.Restore();
        app.Turn();
        AssertHidden(app);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheKeyThatMovesTheFocus_IsNotTold(bool isUp)
    {
        var count = new State<int>(0) { Name = "count" };
        var button = new KeyTarget { UpAction = () => count.Value++ };
        var field = new SecretField();
        field.DownAction = () =>
        {
            button.Focus();
            count.Value++;
        };
        using var app = Create(field, button);
        field.Focus();
        using var listening = app.Inspector.Changes.Listen();
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Q });
        if (isUp)
        {
            app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Q });
        }

        var log = app.Inspector.Changes.ToString();
        Assert.Contains("KeyDown on SecretField", log);
        Assert.DoesNotContain(" Q", log);
        Assert.AreEqual(isUp, log.Contains("KeyUp", StringComparison.Ordinal));

        // The same key in the button is told, once it has gone up.
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Q });
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Q });
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Q });
        Assert.Contains("KeyUp Q", app.Inspector.Changes.ToString());
    }

    [TestMethod]
    public void ALongChain_IsFollowedToItsEnd()
    {
        var text = new State<string?>("hunter1");
        var field = new SecretField();
        field.Bind.Text.BindTo(text);
        var last = new Computed<string?>(() => text.Value);
        for (var i = 0; i < 12; i++)
        {
            var before = last;
            last = new Computed<string?>(() => before.Value);
        }

        var label = new TextBlock().Text(last);
        using var app = Create(field, label);
        AssertHidden(app, label);
    }

    [TestMethod]
    public void AValueWithTwoWaysToASecret_IsOne()
    {
        var text = new State<string?>("hunter1");
        var field = new SecretField();
        field.Bind.Text.BindTo(text);
        var one = new Computed<string?>(() => text.Value);
        var two = new Computed<string?>(() => one.Value + "!");
        var label = new TextBlock().Text(new Computed<string?>(() => one.Value + two.Value));
        using var app = Create(field, label);
        AssertHidden(app, label);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheTextOfAnotherVisual_IsOneWhenTheFieldFollowsIt(bool isFromTheStart)
    {
        var label = new TextBlock("hunter1");
        var field = new SecretField();
        var panel = new VStack(label);
        if (isFromTheStart)
        {
            field.Bind.Text.BindTo(label.Bind.Text);
            panel.Add(field);
        }

        using var app = Create(panel);
        using var listening = app.Inspector.Changes.Listen();
        label.Text = "hunter2";
        app.Turn();
        if (!isFromTheStart)
        {
            field.Bind.Text.BindTo(label.Bind.Text);
            panel.Add(field);
            app.Turn();
        }

        label.Text = "hunter3";
        app.Turn();
        AssertHidden(app);
        AssertHidden(app, label);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ASecretThatIsGoneAgain_WasOne(bool isDrawn)
    {
        var text = new State<string?>("hunter1");
        var field = isDrawn ? new SecretField { Drawn = () => text.Value } : new SecretField { Placed = () => text.Value };
        var panel = new VStack();
        using var app = Create(panel);
        using var listening = app.Inspector.Changes.Listen();
        panel.Add(field);
        app.Turn();
        text.Value = "hunter2";
        app.Turn();
        panel.Remove(field);
        app.Turn();
        AssertHidden(app);
    }

    [TestMethod]
    public void AVisualThatFails_IsTakenForASecret()
    {
        var text = new State<string?>("hunter1");
        var field = new SecretField { Fails = true };
        field.Bind.Text.BindTo(text);
        using var app = Create(field);
        for (var i = 0; i < 2; i++)
        {
            // The tool goes on, and so does the app.
            using var listening = app.Inspector.Changes.Listen();
            text.Value = $"hunter{i + 2}";
            app.Turn();
            AssertHidden(app);
        }
    }

    [TestMethod]
    public void TheLog_KeepsNoObjectInAValueAlive()
    {
        var tag = new State<Tag>(default);
        using var app = Create(new TextBlock(() => $"{tag.Value}"));
        using var listening = app.Inspector.Changes.Listen();
        var reference = Write(app, tag);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.IsFalse(reference.TryGetTarget(out _));
        Assert.Contains("a tag", app.Inspector.Changes.ToString());

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference<object> Write(TestApplication app, State<Tag> tag)
        {
            var value = new object();
            tag.Value = new Tag(value);
            app.Turn();
            tag.Value = default;
            app.Turn();
            return new WeakReference<object>(value);
        }
    }

    private static TestApplication Create(params Visual[] content) => new(() => new Window("Test") { Content = new VStack(content) });

    private static void AssertHidden(TestApplication app)
    {
        Assert.DoesNotContain("hunter", app.Inspector.Changes.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.IsNotEmpty(app.Inspector.Changes.GetEntries());
    }

    private static void AssertHidden(TestApplication app, Visual visual)
    {
        var details = app.Inspector.GetDetails(app.Inspector.GetNode(visual))!;
        foreach (var property in details.Properties)
        {
            Assert.DoesNotContain("hunter", $"{property.Value} {property.Origin}");
        }

        Assert.DoesNotContain("hunter", string.Join("\n", details.Reads.SelectMany(static run => run.Reads)));
    }

    private readonly record struct Tag(object? Value) : IFormattable
    {
        public string ToString(string? format, IFormatProvider? provider) => Value is null ? "nothing" : "a tag";

        public override string ToString() => ToString(null, null);
    }

    private sealed class KeyTarget : Visual
    {
        public Action? UpAction { get; init; }

        protected internal override bool IsFocusable => true;

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(10, 10));

        protected internal override void OnKeyUp(ref KeyEvent e) => UpAction?.Invoke();
    }

    private sealed partial class SecretField : Visual
    {
        [Bindable]
        public partial string? Text { get; set; }

        public Func<string?>? Drawn { get; init; }

        public Func<string?>? Placed { get; init; }

        public Action? DownAction { get; set; }

        public bool Fails { get; init; }

        protected internal override bool IsFocusable => true;

        protected internal override void OnKeyDown(ref KeyEvent e) => DownAction?.Invoke();

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64((Text?.Length ?? 0) * 8, 20));

        protected override void OnArrange(ArrangeContext context) => _ = Placed?.Invoke();

        protected override void OnRender(DrawContext context) => _ = Drawn?.Invoke();

        protected internal override void Describe(ref Semantics semantics)
        {
            if (Fails)
            {
                throw new InvalidOperationException("Failed");
            }

            (semantics.Role, semantics.IsSecret) = (Role.PasswordBox, true);
        }
    }
}
