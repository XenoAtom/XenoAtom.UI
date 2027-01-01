// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Testing;

/// <summary>The checks of <see cref="ControlContract"/>.</summary>
internal sealed class ContractChecks(Func<ActionProbe, Visual> create, ContractOptions options, bool hasProbe)
{
    private const double UsualHeight = 440;
    private const double Padding = 20;
    private const string HolderId = "xaui-contract";

    // What the pointer can do with a control. Without one of these, nobody needs to come to it with a key.
    private const SemanticActions Uses = SemanticActions.Press | SemanticActions.Toggle | SemanticActions.SetValue | SemanticActions.Increase | SemanticActions.Decrease
        | SemanticActions.Expand | SemanticActions.Select | SemanticActions.GoToItem;

    private static readonly Skin s_draft = new DraftSkin();
    private static readonly double[] s_scales = [1.25, 1.5, 2, 3];

    /// <summary>Gets the name of the type, for a message.</summary>
    public string Name { get; private set; } = "The control";

    public void Run(ContractCheck check)
    {
        switch (check)
        {
            case ContractCheck.Meaning:
                VerifyMeaning();
                break;
            case ContractCheck.Tab:
                VerifyTab();
                break;
            case ContractCheck.FreeKeys:
                VerifyFreeKeys();
                break;
            case ContractCheck.Actions:
                VerifyActions();
                break;
            case ContractCheck.CanceledPress:
                VerifyCanceledPress();
                break;
            case ContractCheck.Disabled:
                VerifyDisabled();
                break;
            case ContractCheck.WhoActs:
                VerifyWhoActs();
                break;
            case ContractCheck.FocusIsSeen:
                VerifyFocusIsSeen();
                break;
            case ContractCheck.RightToLeft:
                VerifyRightToLeft();
                break;
            case ContractCheck.Scales:
                VerifyScales();
                break;
            case ContractCheck.Looks:
                VerifyLooks();
                break;
            case ContractCheck.Allocations:
                VerifyAllocations();
                break;
            case ContractCheck.Leaving:
                VerifyLeaving();
                break;
            case ContractCheck.Reload:
                VerifyReload();
                break;
            case ContractCheck.Secret:
                VerifySecret();
                break;
            case ContractCheck.Random:
                var height = GetHeight();
                Explorer.Run(() => CreateWindow(new ActionProbe(), height), options.Application with { RecordFolder = null }, seed: 1, count: 400, options.Has(ContractCheck.FocusIsSeen));
                break;
        }
    }

    private void VerifyMeaning()
    {
        using var stage = Open();
        var node = stage.Node;
        if (FindSilentUser(stage) is { } silent)
        {
            // All other checks ask what it can do, so this comes first.
            throw new TestFailedException(silent == stage.Control || node.Role == Role.None
                ? $"The pointer can use it, and it has no role or no action for a screen reader, and for these checks. Override Describe of {silent}."
                : $"The pointer can use {silent} in it, and a screen reader cannot. Override its Describe.");
        }

        if (node.Role == Role.None)
        {
            Expect(!stage.Control.IsFocusable, "It can have the keyboard, and has no role: a screen reader says nothing. Override Describe.");
            return;
        }

        var isUsed = (node.Actions & Uses) != 0;
        Expect(!isUsed || !string.IsNullOrWhiteSpace(node.Name), $"{node.Role} has no name, so nobody who hears it knows what it is for. Create it with one.");
        var (actions, hasToggle, hasRange) = node.Role switch
        {
            Role.Button or Role.Link or Role.MenuItem => (SemanticActions.Press, false, false),
            Role.ToggleButton or Role.CheckBox or Role.Switch => (SemanticActions.Toggle, true, false),
            Role.RadioButton or Role.Tab => (SemanticActions.Select, false, false),
            // A part of a long text cannot be written back.
            Role.TextBox or Role.PasswordBox or Role.SearchBox => ((node.States & SemanticStates.ReadOnly) == 0 && node.ValuePart is null ? SemanticActions.SetValue : SemanticActions.None, false, false),
            // Without a step somebody can only write the number.
            Role.Slider or Role.NumberBox => ((node.States & SemanticStates.ReadOnly) == 0 && node.Range is not { Step: 0 } ? SemanticActions.Increase | SemanticActions.Decrease : SemanticActions.None, false, true),
            Role.Meter => (SemanticActions.None, false, true),
            _ => (SemanticActions.None, false, false),
        };
        Expect((node.Actions & actions) == actions, $"The role {node.Role} needs the actions {actions}, and it has {node.Actions}.");
        Expect(!hasToggle || node.Toggle != SemanticToggle.None, $"The role {node.Role} has to say whether it is on.");
        Expect(!hasRange || node.Range is not null, $"The role {node.Role} has to say its number and its range.");
        Expect(node.Role != Role.PasswordBox || node.IsSecret, "A PasswordBox has to say that it is a secret. Set IsSecret in Describe.");
    }

    /// <summary>Presses at the center, and finds a visual that uses this and tells nobody what it can do.</summary>
    private static Visual? FindSilentUser(Stage stage)
    {
        if (!stage.CanSee)
        {
            return null;
        }

        var app = stage.App;
        app.MovePointer(stage.Center);
        var over = app.Inspector.GetVisual(((ITestDriver)app).GetPointerTarget(app.Inspector.GetNode(app.Window)));
        var acted = stage.Probe.Count;
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = stage.Center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = stage.Center, Button = PointerButton.Left });
        if (over is null || !stage.Holder.IsSelfOrAround(over) || (stage.HasHeardPress && stage.Probe.Count == acted))
        {
            return null;
        }

        for (var visual = over; visual is not null && visual != stage.Holder; visual = visual.Parent)
        {
            var semantics = SnapshotBuilder.Describe(visual);
            // The press brings a window in an area to the front, and so does this action.
            if (semantics.Role == Role.Window && (semantics.Actions & SemanticActions.Focus) != 0)
            {
                return null;
            }

            // The press can have opened it.
            if ((semantics.Actions & (Uses | SemanticActions.Collapse)) != 0 || (semantics.Role != Role.None && (semantics.States & (SemanticStates.ReadOnly | SemanticStates.Disabled)) != 0))
            {
                return null;
            }
        }

        return over;
    }

    private void VerifyTab()
    {
        using var stage = Open();
        var app = stage.App;
        if (options.WritesTab)
        {
            VerifyWayOut();
            return;
        }

        var forth = Go(stage.Before, stage.After, KeyModifiers.None);

        // Some parts are there only while the control has the keyboard, such as the buttons of the current row of a list. Nobody comes to them from behind, and each can be reached.
        forth.RemoveAll(static visual => !visual.IsEffectivelyVisible);
        var back = Go(stage.After, stage.Before, KeyModifiers.Shift);
        back.Reverse();
        Expect(forth.SequenceEqual(back), $"Tab goes to {Write(forth)}, and Shift+Tab on another way to {Write(back)}.");
        Expect(forth.Count > 0 || (stage.Node.Actions & Uses) == 0, "The pointer can use it, and Tab does not come to it. Override IsFocusable.");

        List<Visual> Go(Visual from, Visual to, KeyModifiers modifiers)
        {
            const int most = 100;
            from.Focus();
            var stops = new List<Visual>();
            for (var i = 0; i < most; i++)
            {
                app.PressKey(Key.Tab, modifiers);
                if (app.Window.FocusedVisual is not { } visual)
                {
                    throw new TestFailedException("Tab takes the keyboard away from everything.");
                }

                if (ReferenceEquals(visual, to))
                {
                    return stops;
                }

                Expect(!stops.Contains(visual), $"Tab does not come out of it: it was at {Write(stops)}, and then at {visual} again.");
                Expect(stage.Holder.IsSelfOrAround(visual), $"Tab went to {visual}, and not to the control or to the next one.");
                stops.Add(visual);
            }

            throw new TestFailedException($"Tab does not come out of it after {most} stops.");
        }

        void VerifyWayOut()
        {
            Expect(stage.FocusByTab(), "Tab does not come to it.");
            app.PressKey(Key.Tab);
            Expect(stage.HasFocus, "Tab does not write in it, but goes on. Leave out ContractOptions.WritesTab.");
            app.PressKey(Key.Escape);
            app.PressKey(Key.Tab);
            Expect(stage.After.IsFocused, "Esc and then Tab do not come out of it, so nobody without a pointer does.");
            app.PressKey(Key.Tab, KeyModifiers.Shift);
            Expect(stage.HasFocus, "Shift+Tab does not come back to it.");
            var node = app.Inspector.Capture(new SnapshotOptions { Target = app.Inspector.GetNode(app.Window.FocusedVisual!) }).Nodes[0];
            Expect(!string.IsNullOrEmpty(node.Help), "Its help does not say how to come out of it, and Tab does not.");
        }

        static string Write(List<Visual> stops) => stops.Count == 0 ? "nothing in it" : string.Join(", ", stops);
    }

    private void VerifyFreeKeys()
    {
        using var stage = Open();
        if (!stage.FocusByTab())
        {
            return;
        }

        (Key Key, KeyModifiers Modifiers, string Reason)[] keys =
        [
            (Key.Escape, KeyModifiers.None, "nobody can leave a dialog around it"),
            (Key.Tab, KeyModifiers.None, "nobody comes out of it"),
            (Key.Tab, KeyModifiers.Shift, "nobody comes out of it"),
            (Key.F6, KeyModifiers.None, "nobody comes to the next pane"),
            (Key.F10, KeyModifiers.Shift, "nobody gets its menu"),
            (Key.J, KeyModifiers.Control, "a command with this key does not run"),
            (Key.F12, KeyModifiers.Control | KeyModifiers.Shift, "a command with this key does not run"),
        ];
        foreach (var (key, modifiers, reason) in keys)
        {
            if (key == Key.Tab && options.WritesTab)
            {
                continue;
            }

            Expect(IsFree(key, modifiers), $"It uses {(modifiers == KeyModifiers.None ? "" : $"{modifiers}+")}{key}, so {reason}.");
        }

        var isButton = stage.App.Inspector.Capture(new SnapshotOptions { Target = stage.App.Inspector.GetNode(stage.App.Window.FocusedVisual!) }).Nodes is [var focused, ..]
            && (focused.Actions & (SemanticActions.Press | SemanticActions.Toggle | SemanticActions.Expand | SemanticActions.Select)) != 0;
        Expect(isButton || stage.App.TextInput is { IsMultiline: true } || IsFree(Key.Enter, KeyModifiers.None), "It uses Enter and is no button, so Enter does not give the main answer of a dialog around it.");

        bool IsFree(Key key, KeyModifiers modifiers)
        {
            (stage.Heard, stage.TakesKeys) = (null, true);
            stage.App.PressKey(key, modifiers);
            return stage.Heard == key;
        }
    }

    private void VerifyActions()
    {
        using var stage = Open();
        var (app, probe) = (stage.App, stage.Probe);
        var actions = stage.Node.Actions;
        if ((actions & SemanticActions.Press) != 0)
        {
            Expect(stage.CanCount, "It can be pressed, and nobody can count it. Use the Verify whose function gets a probe, and call its Acted when the control acts.");
            ExpectOnce("a click", () => stage.Subject.Click());
            ExpectOnce("Press of a screen reader", () => stage.Subject.Press());
            Expect(stage.FocusByTab(), "No key can press it, because it cannot have the keyboard.");
            foreach (var key in new[] { Key.Enter, Key.Space })
            {
                ExpectOnce($"{key}, held down", () =>
                {
                    Send(InputEventKind.KeyDown, key, isRepeat: false);
                    Send(InputEventKind.KeyDown, key, isRepeat: true);
                    Send(InputEventKind.KeyDown, key, isRepeat: true);
                    Send(InputEventKind.KeyUp, key, isRepeat: false);
                });
            }
        }

        if ((actions & SemanticActions.Toggle) != 0)
        {
            ExpectOther("a click", () => stage.Subject.Click());
            ExpectOther("Toggle of a screen reader", () => stage.Subject.Toggle());
            Expect(stage.FocusByTab(), "No key can turn it on or off, because it cannot have the keyboard.");
            ExpectOther("Space", () => app.PressKey(Key.Space));

            // It can have three states, so a second turn does not always come back to the first one.
            Send(InputEventKind.KeyDown, Key.Space, isRepeat: false);
            var held = stage.Node.Toggle;
            Send(InputEventKind.KeyDown, Key.Space, isRepeat: true);
            Expect(stage.Node.Toggle == held, "Space, held down, turns it on and off again and again. Leave out a key with IsRepeat.");
            Send(InputEventKind.KeyUp, Key.Space, isRepeat: false);
        }

        if ((actions & SemanticActions.Increase) != 0 && stage.Node.Range is not null)
        {
            Expect(stage.FocusByTab(), "No key can change it, because it cannot have the keyboard.");

            // It can begin at one of its ends, and there is room on the other side then.
            Do(SemanticActions.Decrease);
            Do(SemanticActions.Increase);
            var down = Do(SemanticActions.Decrease);
            var up = Do(SemanticActions.Increase);
            Expect(up > 0, "Increase of a screen reader does not make its number larger.");
            Expect(down < 0, "Decrease of a screen reader does not make its number smaller.");
            Do(SemanticActions.Decrease);
            Expect(Change(() => app.PressKey(Key.Up)) > 0, "The arrow up does not make its number larger.");
            Expect(Change(() => app.PressKey(Key.Down)) < 0, "The arrow down does not make its number smaller.");
        }

        if (stage.Node is { Role: Role.TextBox or Role.PasswordBox or Role.SearchBox } field && (field.States & SemanticStates.ReadOnly) == 0)
        {
            Expect(stage.FocusByTab() && app.TextInput is not null, $"The role {field.Role} takes no text from the keyboard.");
            Expect(app.Window.FocusedVisual!.IsTextTarget, "It takes text, and the arrows and letters go to groups and commands around it. Override IsTextTarget.");

            // One character, because it can have a limit.
            stage.Subject.Fill("");
            app.Type("7");
            Expect(stage.Node.Value?.Length == 1, $"After the key 7 its value has {stage.Node.Value?.Length ?? 0} characters.");
            stage.Subject.Fill("");
            Expect(string.IsNullOrEmpty(stage.Node.Value), "After a screen reader has removed the text, it still has one.");
            stage.Subject.Fill("8");
            Expect(stage.Node.Value?.Length == 1, $"After a screen reader has set 8, its value has {stage.Node.Value?.Length ?? 0} characters.");
        }

        if ((actions & SemanticActions.Expand) != 0)
        {
            stage.Subject.Expand();
            Expect((stage.Node.States & SemanticStates.Expanded) != 0, "After Expand of a screen reader it does not say that it is open.");
            stage.Subject.Collapse();
            Expect(!IsOpen(), "After Collapse of a screen reader it says that it is open.");
            Expect(stage.FocusByTab(), "No key can open it, because it cannot have the keyboard.");
            foreach (var key in new[] { Key.Enter, Key.Space, Key.Down, Key.Right })
            {
                if (!IsOpen())
                {
                    app.PressKey(key);
                }
            }

            if (!IsOpen())
            {
                // Where somebody writes, all of these belong to the text.
                app.PressKey(Key.Down, KeyModifiers.Alt);
            }

            Expect(IsOpen(), "Neither Enter nor Space nor an arrow nor Alt+Down opens it.");
            app.PressKey(Key.Escape);
            if (IsOpen())
            {
                app.PressKey(Key.Left);
            }

            Expect(!IsOpen(), "Neither Escape nor the arrow to the left closes it.");
            Expect(stage.Control.IsSelfOrAround(app.Window.FocusedVisual), "The keyboard does not come back to it when it closes.");
            Expect(probe.Count == 0 || stage.CanCount, "It acts when it only opens and closes.");
            VerifyList(stage);
        }

        VerifyChoices(stage);

        bool IsOpen() => (stage.Node.States & SemanticStates.Expanded) != 0;

        void Send(InputEventKind kind, Key key, bool isRepeat) => app.Send(new InputEvent { Kind = kind, Key = key, IsRepeat = isRepeat });

        void ExpectOnce(string what, Action act)
        {
            var before = probe.Count;
            act();
            Expect(probe.Count == before + 1, $"After {what} it has acted {probe.Count - before} times, and not once.");
        }

        void ExpectOther(string what, Action act)
        {
            var (toggle, count) = (stage.Node.Toggle, probe.Count);
            act();
            Expect(!hasProbe || probe.Count == count + 1, $"After {what} it has acted {probe.Count - count} times, and not once.");
            Expect(stage.Node.Toggle != toggle, $"After {what} it is not turned on or off.");
        }

        double Do(SemanticActions action) => Change(() => ((ITestDriver)app).Perform(stage.Subject.Target, action, value: null));

        double Change(Action act)
        {
            var before = stage.Node.Range?.Value ?? 0;
            act();
            return (stage.Node.Range?.Value ?? 0) - before;
        }
    }

    /// <summary>One of several can be chosen in a list that opens.</summary>
    private void VerifyList(Stage stage)
    {
        var (app, probe) = (stage.App, stage.Probe);
        if (stage.Node.Role != Role.ComboBox)
        {
            return;
        }

        stage.Subject.Expand();
        Expect(stage.GetChoices().Count >= 2, "Nobody can choose something in its list. Create it with two choices or more that have the action Select.");
        foreach (var choice in stage.GetChoices())
        {
            Expect(!string.IsNullOrWhiteSpace(choice.Name), $"{choice} can be chosen and has no name, so nobody who hears it knows what it is.");
        }

        ExpectChoice("Select of a screen reader", isFromProgram: true, other => ((ITestDriver)app).Perform(other.Target, SemanticActions.Select, value: null));
        ExpectChoice("a click", isFromProgram: false, stage.Click);
        ExpectChoice("an arrow and Enter", isFromProgram: false, other =>
        {
            app.PressKey(stage.GetChoices() is [var first, ..] && first.Target == stage.GetChosen() ? Key.Down : Key.Up);
            app.PressKey(Key.Enter);
        });

        void ExpectChoice(string what, bool isFromProgram, Action<UINode> act)
        {
            if ((stage.Node.States & SemanticStates.Expanded) == 0)
            {
                stage.Subject.Expand();
            }

            app.FinishMotion();
            var (value, count, chosen) = (stage.Node.Value, probe.Count, stage.GetChosen());
            act(stage.GetChoices().First(choice => choice.Target != chosen));
            Expect(stage.Node.Value != value, $"After {what} it has the same value.");
            Expect((stage.Node.States & SemanticStates.Expanded) == 0, $"After {what} its list is still open.");
            Expect(stage.Control.IsSelfOrAround(app.Window.FocusedVisual), $"After {what} the keyboard does not come back to it.");
            Expect(!hasProbe || probe.Count == count + 1, $"After {what} it has acted {probe.Count - count} times, and not once.");
            Expect(probe.IsFromProgram is not { } isProgram || isProgram == isFromProgram, $"After {what} its event says that a {(isFromProgram ? "person" : "program")} has acted.");
        }
    }

    /// <summary>One of several can be chosen, such as in a group of radio buttons or in a list.</summary>
    private void VerifyChoices(Stage stage)
    {
        var (app, probe) = (stage.App, stage.Probe);
        if (stage.GetChoices() is not [var first, var second, ..])
        {
            return;
        }

        foreach (var choice in stage.GetChoices())
        {
            Expect(!string.IsNullOrWhiteSpace(choice.Name), $"{choice} can be chosen and has no name, so nobody who hears it knows what it is.");
        }

        // Each begins at another one, because what is chosen already does not have to act.
        Choose(first);
        ExpectChoice("Select of a screen reader", () => Choose(second), second.Target);
        ExpectChoice("a click", () => stage.Click(first), first.Target);
        Expect(stage.FocusByTab(), "No key can choose something, because it cannot have the keyboard.");
        ExpectChoice("an arrow", () =>
        {
            app.PressKey(Key.Down);
            if (stage.GetChosen() == first.Target)
            {
                app.PressKey(Key.Right);
            }
        }, target: null);

        void Choose(UINode choice) => Expect(((ITestDriver)app).Perform(choice.Target, SemanticActions.Select, value: null), $"{choice} refuses Select of a screen reader.");

        void ExpectChoice(string what, Action act, NodeRef? target)
        {
            var (chosen, count) = (stage.GetChosen(), probe.Count);
            act();
            var now = stage.GetChosen();
            Expect(now is not null && now != chosen && (target is null || now == target), $"After {what} it has not chosen another one.");
            Expect(!hasProbe || probe.Count == count + 1, $"After {what} it has acted {probe.Count - count} times, and not once.");
        }
    }

    private void VerifyCanceledPress()
    {
        (string Reason, Action<Stage> Cancel, Action<Stage> Undo)[] ways =
        [
            ("it was removed", static stage => stage.Holder.Remove(stage.Control), static stage => stage.Holder.Add(stage.Control)),
            ("it was hidden", static stage => stage.Control.IsVisible = false, static stage => stage.Control.IsVisible = true),
            ("it was disabled", static stage => stage.Control.IsEnabled = false, static stage => stage.Control.IsEnabled = true),
            ("another window came to the front", static stage => stage.App.ChangeState(WindowState.None), static stage => stage.App.ChangeState(WindowState.Active)),
            ("the system took the pointer away", static stage => stage.App.Send(new InputEvent { Kind = InputEventKind.PointerCanceled }), static _ => { }),
            ("a dialog opened", static stage => stage.OpenDialog(), static stage => stage.CloseDialog()),
            ("the pointer left it", static stage => stage.App.MovePointer(new PointF64(1, 1)), static _ => { }),
        ];
        foreach (var (reason, cancel, undo) in ways)
        {
            using var stage = Open();
            if ((stage.Node.Actions & (SemanticActions.Press | SemanticActions.Toggle)) == 0 || !stage.CanSee)
            {
                return;
            }

            stage.App.ChangeState(WindowState.Active);
            var (center, toggle) = (stage.Subject.Bounds.Center, stage.Node.Toggle);
            stage.App.MovePointer(center);
            stage.App.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
            cancel(stage);
            stage.App.Turn();
            var isLeft = reason == ways[^1].Reason;
            stage.App.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = isLeft ? new PointF64(1, 1) : center, Button = PointerButton.Left });
            undo(stage);
            stage.App.Turn();
            var node = stage.Node;
            Expect(stage.Probe.Count == 0 && node.Toggle == toggle, $"It acts after a press although {reason}.");
            Expect((node.States & SemanticStates.Pressed) == 0, $"It stays pressed after {reason}.");
        }
    }

    private void VerifyDisabled()
    {
        using var stage = Open();
        var choices = stage.GetChoices();
        if (((stage.Node.Actions & Uses) == 0 && choices.Count == 0) || !stage.CanSee)
        {
            return;
        }

        var (hasFocus, chosen) = (stage.FocusByTab(), stage.GetChosen());
        stage.Control.IsEnabled = false;
        stage.App.Turn();
        var before = stage.Node;
        Expect((before.States & SemanticStates.Disabled) != 0, "It does not say that it is disabled.");
        Expect(!hasFocus || stage.Holder.IsSelfOrAround(stage.App.Window.FocusedVisual), "It loses the keyboard when it is disabled for a while.");
        stage.App.PressKey(Key.Enter);
        stage.App.PressKey(Key.Space);
        stage.App.PressKey(Key.Up);
        stage.App.PressKey(Key.Down);
        stage.Subject.Click();
        foreach (var action in Enum.GetValues<SemanticActions>())
        {
            if ((before.Actions & Uses & action) != 0)
            {
                Expect(!((ITestDriver)stage.App).Perform(before.Target, action, action switch { SemanticActions.SetValue => "7", SemanticActions.GoToItem => "0", _ => null }), $"It does {action} for a screen reader although it is disabled.");
            }
        }

        foreach (var choice in choices)
        {
            Expect(!((ITestDriver)stage.App).Perform(choice.Target, SemanticActions.Select, value: null), "It does Select for a screen reader although it is disabled.");
        }

        var after = stage.Node;
        Expect(stage.GetChosen() == chosen, "Something else is chosen although it is disabled.");
        Expect(stage.Probe.Count == 0, "It acts although it is disabled.");
        Expect((after.Toggle, after.Value, after.Range) == (before.Toggle, before.Value, before.Range), "Its value changes although it is disabled.");
    }

    private void VerifyWhoActs()
    {
        using var stage = Open();
        if (!stage.CanCount || !stage.CanSee)
        {
            return;
        }

        if (stage.GetChoices() is [var first, var second, ..])
        {
            var driver = (ITestDriver)stage.App;
            driver.Perform(first.Target, SemanticActions.Select, value: null);
            stage.Click(second);
            Expect(stage.Probe.IsFromProgram is null or false, "After a click of a person its event says that a program has acted.");
            var hasEvent = stage.Probe.IsFromProgram is not null;
            driver.Perform(first.Target, SemanticActions.Select, value: null);
            Expect(!hasEvent || stage.Probe.IsFromProgram is not false, "After the action of a program its event says that a person has acted.");
            return;
        }

        var action = stage.Node.Actions & (SemanticActions.Press | SemanticActions.Toggle);
        if (action == 0)
        {
            return;
        }

        stage.Subject.Click();
        if (stage.Probe.IsFromProgram is not { } isFromProgram)
        {
            return;
        }

        Expect(!isFromProgram, "After a click of a person its event says that a program has acted.");
        ((ITestDriver)stage.App).Perform(stage.Subject.Target, (action & SemanticActions.Press) != 0 ? SemanticActions.Press : SemanticActions.Toggle, value: null);
        Expect(stage.Probe.IsFromProgram is not false, "After the action of a program its event says that a person has acted.");
        if (stage.FocusByTab())
        {
            stage.App.PressKey(Key.Space);
            Expect(stage.Probe.IsFromProgram is not true, "After a key of a person its event says that a program has acted.");
        }
    }

    private void VerifyFocusIsSeen()
    {
        using var stage = Open();
        stage.App.FinishMotion();
        var before = stage.Capture();
        if (before is null || !stage.FocusByTab())
        {
            return;
        }

        stage.App.FinishMotion();
        Expect(stage.Capture() is { } after && !BitmapComparison.Compare(before, after).IsEqual, "It looks the same with the keyboard and without it.");
    }

    private void VerifyRightToLeft()
    {
        using var stage = Open();
        stage.App.FinishMotion();
        var (size, places) = (stage.Control.Size, GetPlaces(stage.Control, isRightToLeft: false));
        stage.App.Window.FlowDirection = FlowDirection.RightToLeft;
        stage.App.Turn();
        stage.App.FinishMotion();
        Expect(IsNear(stage.Control.Size, size), Invariant($"It is {size} large from left to right, and {stage.Control.Size} from right to left."));
        var mirrored = GetPlaces(stage.Control, isRightToLeft: true);
        foreach (var (visual, place) in places)
        {
            if (mirrored.TryGetValue(visual, out var now))
            {
                Expect(
                    Math.Abs(now.Left - place.Right) <= 1,
                    Invariant($"{visual} in it is at {place.Left:0.##} from left to right, so it has to be at {place.Right:0.##} from right to left. It is at {now.Left:0.##}."));
            }
        }

        // The room at the left and at the right of each visual, in the one around it. A part that always goes from left to right is not mirrored,
        // and a link in a text is where its words are.
        static Dictionary<Visual, (double Left, double Right)> GetPlaces(Visual control, bool isRightToLeft)
        {
            var places = new Dictionary<Visual, (double, double)>();
            Visit(control);
            return places;

            void Visit(Visual around)
            {
                foreach (var child in around.UntrackedChildren)
                {
                    if (child.IsVisible && child is not ParagraphLink && around.IsRightToLeft == isRightToLeft)
                    {
                        places.Add(child, (child.Position.X, around.Size.Width - child.Position.X - child.Size.Width));
                        Visit(child);
                    }
                }
            }
        }
    }

    private void VerifyScales()
    {
        using var stage = Open();
        var size = stage.Control.Size;
        var wasSeen = !stage.IsBlank();

        // Each of several choices goes to whole pixels for itself, and so does an icon in it.
        var choices = stage.GetChoices().Count;
        var parts = choices > 1 ? choices + CountIcons(stage.Control) : 1;
        foreach (var scale in s_scales)
        {
            stage.App.SetScale(scale);
            Expect(IsNear(stage.Control.Size, size, parts), Invariant($"It is {size} large at the scale 1, and {stage.Control.Size} at {scale}."));
            if (stage.CanSee)
            {
                Expect(!wasSeen || !stage.IsBlank(), Invariant($"There is nothing to see of it at the scale {scale}."));
            }
        }
    }

    private void VerifyLooks()
    {
        var large = Theme.Marcato with { TextScale = 2 };
        foreach (var (skin, theme) in new[] { (Skin.Default, large), (s_draft, Theme.Nocturne), (s_draft, large) })
        {
            using var stage = Open();
            var app = stage.App;
            var wasSeen = !stage.IsBlank();
            var look = $"{(ReferenceEquals(skin, s_draft) ? "the Draft skin" : "the skin of Timbre")} with {theme.Name} and texts of {Math.Round(theme.TextScale * 100)} %";
            app.Run(() => app.Application.Use(skin).Use(theme));
            app.Turn();
            app.FinishMotion();
            VerifyTexts(stage.Control, look);
            if (!stage.CanSee)
            {
                continue;
            }

            var usual = stage.Capture();
            Expect(!wasSeen || !stage.IsBlank(), $"There is nothing to see of it in {look}.");
            if (!options.Has(ContractCheck.FocusIsSeen) || !stage.FocusByTab())
            {
                continue;
            }

            app.FinishMotion();
            Expect(!IsSame(usual, stage.Capture()), $"It looks the same with the keyboard and without it in {look}.");
            if (options.Has(ContractCheck.Disabled) && (stage.Node.Actions & Uses) != 0)
            {
                app.PressKey(Key.Tab, KeyModifiers.Shift);
                app.Run(() => stage.Control.IsEnabled = false);
                app.Turn();
                app.FinishMotion();
                Expect(!IsSame(usual, stage.Capture()), $"It looks the same when it is disabled in {look}.");
            }
        }

        static bool IsSame(Bitmap? one, Bitmap? other) => one is not null && other is not null && BitmapComparison.Compare(one, other).IsEqual;

        static void VerifyTexts(Visual control, string look)
        {
            // What scrolls is larger than its place.
            foreach (var child in control.UntrackedChildren)
            {
                if (child.IsPresent && child is not ScrollViewer)
                {
                    Expect(
                        child is not TextBlock || (child.Position.X >= -1 && child.Position.Y >= -1 && child.Position.X + child.Size.Width <= control.Size.Width + 1 && child.Position.Y + child.Size.Height <= control.Size.Height + 1),
                        Invariant($"{child} is {child.Size} large at {child.Position}, and {control} around it only {control.Size}, in {look}."));
                    Expect(
                        child is not TextBlock { Shown: { Text.IsEmpty: false } lines } || (lines.Width <= child.Size.Width + 1 && lines.Height <= child.Size.Height + 1),
                        Invariant($"{child} is cut: it has {child.Size} for its text, in {look}."));
                    VerifyTexts(child, look);
                }
            }
        }
    }

    private void VerifyAllocations()
    {
        // Two pictures read where the keyboard is when it goes from one to the other, and a value with a second reader needs a list for them. It goes with the
        // last reader, see the doc of XenoAtom.Reactive about performance.
        const int bytesPerReaderList = 64;

        // A platform that reads the text around the caret gets a new string for each move of it. This is the work of the platform.
        using var stage = Open(options.Application with { Features = options.Application.Features & ~PlatformFeatures.TextAroundCaret });
        var app = stage.App;
        if (stage.CanSee)
        {
            var center = stage.Center;
            ExpectNone("The pointer over it", () =>
            {
                app.MovePointer(center);
                app.LeavePointer();
            });

            // What opens makes what is in it.
            if ((stage.Node.Actions & SemanticActions.Expand) == 0)
            {
                ExpectNone("A press", () => Click(center));
            }
        }

        // From its neighbor, so that the keyboard comes to it each time.
        stage.Before.Focus();
        ExpectNone("Tab through it", () =>
        {
            app.PressKey(Key.Tab);
            if (options.WritesTab)
            {
                // Shift+Tab would change its text.
                stage.Before.Focus();
            }
            else
            {
                app.PressKey(Key.Tab, KeyModifiers.Shift);
            }
        }, bytesPerReaderList);
        if (options.Change is { } change)
        {
            var control = stage.Control;

            // What the property itself allocates counts too.
            Action set = () => change(control);
            ExpectNone("A new value", () => app.Run(set));
        }

        void Click(PointF64 center)
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
            app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = center, Button = PointerButton.Left });
        }

        void ExpectNone(string what, Action action, int allowed = 0)
        {
            // Who hears of an action gets an object that says what has happened.
            const int bytesPerEvent = 64;
            var (acted, clicks) = (stage.Probe.Count, stage.ButtonClicks);
            action();
            var events = Math.Max(stage.Probe.Count - acted, stage.ButtonClicks - clicks);
            var bytes = app.Allocations(action);
            Expect(bytes <= allowed + (events * bytesPerEvent), Invariant($"{what} allocates {bytes} bytes. Set ConcurrentGarbageCollection and TieredCompilation of the test project to false before you look for them."));
        }
    }

    private void VerifyLeaving()
    {
        using var stage = Open();
        var app = stage.App;
        var hadFocus = stage.FocusByTab();
        if (stage.CanSee)
        {
            app.MovePointer(stage.Center);
            app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = stage.Center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        }

        var gone = stage.Remove();
        app.Turn();
        Expect(!hadFocus || app.Window.FocusedVisual == stage.After || app.Window.FocusedVisual == stage.Before, $"It goes with the keyboard, and then {app.Window.FocusedVisual?.ToString() ?? "nobody"} has it, and not its neighbor.");
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(1, 1), Button = PointerButton.Left });
        app.LeavePointer();
        app.FinishMotion();
        const string timerRuns = "It is gone, and its timer still runs. Stop it in OnDetached.";
        Expect(app.Application.Timers.IsEmpty, timerRuns);

        // It can also have one of the clock. Those of the window system end by then, and one that repeats does not.
        app.Advance(TimeSpan.FromSeconds(30));
        Expect(app.NextTimer is null, timerRuns);
        Expect(app.Platform.NextFrame is null, "It is gone, and the window still draws one frame after the other.");
        app.ExpectCollected(gone);
    }

    private void VerifyReload()
    {
        using var stage = Open();
        if (stage.Node.Role == Role.None && !stage.CanSee)
        {
            return;
        }

        var app = stage.App;
        var isSecret = stage.Node.IsSecret;
        if (stage.FocusByTab())
        {
            if (app.TextInput is not null)
            {
                app.Type("7a");
            }
            else if ((stage.Node.Actions & SemanticActions.Toggle) != 0)
            {
                app.PressKey(Key.Space);
            }
            else if ((stage.Node.Actions & SemanticActions.Increase) != 0)
            {
                app.PressKey(Key.Up);
            }
            else if (stage.GetChoices().Count > 1)
            {
                app.PressKey(Key.Down);
                app.PressKey(Key.Right);
            }
            else if ((stage.Node.Actions & SemanticActions.Press) == 0)
            {
                app.PressKey(Key.PageDown);
            }
        }

        app.LeavePointer();
        Settle();
        var (before, picture) = (app.Find(HolderId).GetTree(), Draw());
        app.Run(() => Expect(HotReload.Reload(app.Application), "Hot reload has not run."));
        Settle();
        if (isSecret)
        {
            var value = GetSubject(app).Node.Value;
            Expect(string.IsNullOrEmpty(value), "After hot reload it still has the secret that a person has written.");
            return;
        }

        var after = app.Find(HolderId).GetTree();
        Expect(before == after, $"Hot reload loses what a person has changed. Override OnReloaded. Before:\n{before}\nAfter:\n{after}");

        // Not everything that a person sees is told to a screen reader, such as how far something is scrolled.
        var comparison = BitmapComparison.Compare(picture, Draw(), tolerance: 1);
        Expect(comparison.IsEqual, $"After hot reload it looks another way, so it has lost something that a person has changed. Override OnReloaded. {comparison}");

        void Settle()
        {
            app.FinishMotion();
            if (options.Application.WaitsForImages)
            {
                // A key can have scrolled to images that are not read yet.
                app.WaitForImages();
                app.FinishMotion();
            }
        }

        Bitmap Draw() => app.Inspector.Render(new PictureRequest { ShowSecrets = true, RestsPulses = true }).Bitmap!;
    }

    private void VerifySecret()
    {
        const string secret = "Zx9Qw";
        using var stage = Open();
        if (!stage.Node.IsSecret)
        {
            return;
        }

        var app = stage.App;
        using var listening = app.Inspector.Changes.Listen();
        if (stage.FocusByTab() && app.TextInput is not null)
        {
            app.Type(secret);
            ExpectHidden("The text for an input method", app.TextInput?.TextAround ?? "");
        }

        if ((stage.Node.Actions & SemanticActions.SetValue) != 0)
        {
            stage.Subject.Fill(secret);
        }

        ExpectHidden("The tree", app.GetTree());
        ExpectHidden("The change log", app.Inspector.Changes.ToString());
        foreach (var node in app.Inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual }).Nodes)
        {
            ExpectHidden($"A property of {node.Type}", string.Join('\n', app.Inspector.GetDetails(node.Target)?.Properties.Select(static property => property.Value) ?? []));
        }

        static void ExpectHidden(string what, string text) => Expect(!text.Contains(secret, StringComparison.OrdinalIgnoreCase), $"{what} shows its secret.");
    }

    private Stage Open() => Open(options.Application);

    private Stage Open(TestOptions application)
    {
        var probe = new ActionProbe();
        var stage = new Stage(new TestApplication(() => CreateWindow(probe), application), probe, hasProbe);
        Name = SnapshotBuilder.GetTypeName(stage.Control);
        return stage;
    }

    /// <summary>Gets how high the window has to be, so that Tab never leads out of it, also with the largest texts that the random keys choose.</summary>
    private double GetHeight()
    {
        using var stage = Open();
        stage.App.System.TextScale = 2;
        return Math.Max(UsualHeight, Math.Ceiling(stage.After.GetPositionInWindow().Y + stage.After.Size.Height + Padding));
    }

    /// <summary>The control has a neighbor on each side, so that the keyboard can come and go.</summary>
    private Window CreateWindow(ActionProbe probe, double height = UsualHeight)
    {
        var control = create(probe) ?? throw new InvalidOperationException("The function has created no control.");
        if (!hasProbe && control is Button button)
        {
            button.Clicked += (_, e) => probe.Acted(e);
        }
        else if (!hasProbe && control is Link link)
        {
            link.Clicked += (_, e) => probe.Acted(e);
        }

        return new Window("Contract")
        {
            Width = 600,
            Height = height,

            // The window of an app has to be large enough for its controls. This is not a question for the control.
            MinWidth = 600, MinHeight = height,
            Content = new VStack(new Button("Before"), new VStack(control) { Id = HolderId }, new Button("After")) { Spacing = 12, Padding = new InsetsF64(Padding) },
        };
    }

    /// <summary>Gets the node of the control, which is the first one in its place.</summary>
    private static TestNode GetSubject(TestApplication app) => app.Find<Visual>(static visual => visual.Parent is { Id: HolderId });

    private static int CountIcons(Visual visual)
    {
        var count = visual is Icon { IsEffectivelyVisible: true } ? 1 : 0;
        foreach (var child in visual.Children)
        {
            count += CountIcons(child);
        }

        return count;
    }

    private static bool IsNear(SizeF64 one, SizeF64 other, int parts = 1) => Math.Abs(one.Width - other.Width) <= 1.01 * parts && Math.Abs(one.Height - other.Height) <= 1.01 * parts;

    private static string Invariant(FormattableString text) => FormattableString.Invariant(text);

    private static void Expect(bool condition, string message)
    {
        if (!condition)
        {
            throw new TestFailedException(message);
        }
    }

    /// <summary>An application with the control, for one check.</summary>
    private sealed class Stage : IDisposable
    {
        private readonly bool _hasProbe;
        private Visual? _control;
        private Layer? _dialog;

        public Stage(TestApplication app, ActionProbe probe, bool hasProbe)
        {
            (App, Probe, _hasProbe) = (app, probe, hasProbe);
            var children = ((VStack)app.Window.Content!).Children;
            (Before, Holder, After) = (children[0], (VStack)children[1], children[2]);
            _control = Holder.Children[0];
            Holder.OnKeyDown((_, ref e) =>
            {
                // Nobody has used the key. While somebody asks for this, the window must not do something with it.
                Heard = e.Key;
                e.IsHandled |= TakesKeys;
            });
            Holder.OnPointerPressed((_, ref _) => HasHeardPress = true);
            Holder.AddHandler(Button.ClickedEvent, (_, _) => ButtonClicks++);
            Subject = GetSubject(app);
        }

        public TestApplication App { get; }

        public ActionProbe Probe { get; }

        public Visual Before { get; }

        public VStack Holder { get; }

        public Visual After { get; }

        public Visual Control => _control!;

        public TestNode Subject { get; }

        public UINode Node => Subject.Node;

        /// <summary>Gets or sets whether the keys that the control has not used end here.</summary>
        public bool TakesKeys { get; set; }

        /// <summary>Gets or sets the last key that the control has not used.</summary>
        public Key? Heard { get; set; }

        /// <summary>Gets whether a press was not used by the control.</summary>
        public bool HasHeardPress { get; private set; }

        /// <summary>Gets how often a button in the control was clicked. The probe does not hear of a button that is only a part of it.</summary>
        public int ButtonClicks { get; private set; }

        public bool CanCount => _hasProbe || _control is Button or Link;

        public bool CanSee => Control.Size is { Width: > 0, Height: > 0 };

        public PointF64 Center => new RectF64(Control.GetPositionInWindow(), Control.Size).Center;

        /// <summary>Gets whether the keyboard is in the control.</summary>
        public bool HasFocus => Holder.IsSelfOrAround(App.Window.FocusedVisual) && App.Window.FocusedVisual != Holder;

        /// <summary>Gives the keyboard to the control as a person does.</summary>
        /// <returns>Whether it is in the control now.</returns>
        public bool FocusByTab()
        {
            Before.Focus();
            App.PressKey(Key.Tab);
            return HasFocus;
        }

        /// <summary>Gets what can be chosen in the control now.</summary>
        public List<UINode> GetChoices() => [.. GetNodes().Where(static node => (node.Actions & SemanticActions.Select) != 0 && (node.States & SemanticStates.Disabled) == 0)];

        /// <summary>Gets what is chosen in the control, or <see langword="null"/>.</summary>
        public NodeRef? GetChosen()
        {
            foreach (var node in GetNodes())
            {
                if ((node.Actions & SemanticActions.Select) != 0 && (node.States & SemanticStates.Selected) != 0)
                {
                    return node.Target;
                }
            }

            return null;
        }

        /// <summary>Clicks on something in the control as a person does.</summary>
        public void Click(UINode node)
        {
            var center = node.Bounds.Center;
            App.MovePointer(center);
            App.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
            App.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = center, Button = PointerButton.Left });
        }

        private IEnumerable<UINode> GetNodes() => App.Inspector.Capture(new SnapshotOptions { Target = Subject.Target }).Nodes;

        public Bitmap? Capture() => CanSee ? Subject.Capture(new CaptureOptions { ShowSecrets = true }) : null;

        /// <summary>Gets whether the control shows nothing but the ground of the window.</summary>
        public bool IsBlank()
        {
            if (Capture() is not { } picture)
            {
                return true;
            }

            // The window has a padding of 20, so no control is at 10.
            var window = App.Capture();
            var size = picture.Pixels.Length / (picture.Size.Width * picture.Size.Height);
            var place = window.Size.Width * 10 / 600;
            var ground = window.Pixels.Slice(((place * window.Size.Width) + place) * size, size);
            for (var i = 0; i < picture.Pixels.Length; i += size)
            {
                if (!picture.Pixels.Slice(i, size).SequenceEqual(ground))
                {
                    return false;
                }
            }

            return true;
        }

        public void OpenDialog()
        {
            _dialog = new Layer { Content = new Button("Yes"), IsModal = true };
            _dialog.Open(Holder);
        }

        public void CloseDialog() => _dialog?.Close();

        /// <summary>Takes the control out of the window, and forgets it.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public WeakReference Remove()
        {
            var gone = new WeakReference(_control);
            Holder.Remove(_control!);
            _control = null;
            return gone;
        }

        public void Dispose() => App.Dispose();
    }
}
