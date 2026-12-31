// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The contract finds each fault, and only this one: a control that is right passes.</summary>
[TestClass]
public sealed partial class ControlContractFaultTests
{
    private static readonly List<object> s_kept = [];
    private static object? s_last;

    // These failures are what the tests want.
    private static readonly ContractOptions s_quiet = new() { Application = new TestOptions { RecordFolder = null } };

    public enum Fault
    {
        None,
        NoRole,
        NoName,
        NoToggle,
        NoFocus,
        TrapsTab,
        UsesEscape,
        UsesUnknownKeys,
        NoSpace,
        RepeatedKeyPressesAgain,
        ToolDoesNothing,
        ActsOnPress,
        StaysPressed,
        ActsWhenDisabled,
        HidesFocus,
        IsNotMirrored,
        GrowsWithTheScale,
        Allocates,
        AllocatesWithoutFocus,
        KeepsATimer,
        KeepsATimerForOnce,
        KeepsItself,
        ForgetsAtReload,
        FailsAtAKey,
    }

    [TestMethod]
    [DataRow(Fault.NoRole, "Meaning: The pointer can use it, and it has no role")]
    [DataRow(Fault.NoName, "Meaning: Switch has no name")]
    [DataRow(Fault.NoToggle, "Meaning: The role Switch has to say whether it is on")]
    [DataRow(Fault.NoFocus, "Tab: The pointer can use it, and Tab does not come to it")]
    [DataRow(Fault.TrapsTab, "Tab: Tab does not come out of it")]
    [DataRow(Fault.UsesEscape, "FreeKeys: It uses Escape")]
    [DataRow(Fault.UsesUnknownKeys, "FreeKeys: It uses Control+J")]
    [DataRow(Fault.NoSpace, "Actions: After Space it is not turned on or off")]
    [DataRow(Fault.RepeatedKeyPressesAgain, "Actions: Space, held down, turns it on and off again and again")]
    [DataRow(Fault.ToolDoesNothing, "Actions: After Toggle of a screen reader it is not turned on or off")]
    [DataRow(Fault.ActsOnPress, "CanceledPress: It acts after a press although it was removed")]
    [DataRow(Fault.StaysPressed, "CanceledPress: It stays pressed after it was removed")]
    [DataRow(Fault.ActsWhenDisabled, "Disabled: Its value changes although it is disabled")]
    [DataRow(Fault.HidesFocus, "FocusIsSeen: It looks the same")]
    [DataRow(Fault.IsNotMirrored, "RightToLeft: Probe in it is at 2")]
    [DataRow(Fault.GrowsWithTheScale, "Scales: It is ")]
    [DataRow(Fault.Allocates, "Allocations: The pointer over it allocates")]
    [DataRow(Fault.KeepsATimer, "Leaving: It is gone, and its timer still runs")]
    [DataRow(Fault.AllocatesWithoutFocus, "Allocations: Tab through it allocates")]
    [DataRow(Fault.KeepsATimerForOnce, "Leaving: It is gone, and its timer still runs")]
    [DataRow(Fault.KeepsItself, "Leaving: Lever \"Power\" is still in memory")]
    [DataRow(Fault.ForgetsAtReload, "Reload: Hot reload loses what a person has changed")]
    [DataRow(Fault.FailsAtAKey, "Random: The application fails after 2 actions")]
    public void EachFault_IsFound(Fault fault, string message)
    {
        var failure = Assert.ThrowsExactly<TestFailedException>(() => Verify(fault));
        Assert.StartsWith("Lever does not do what each control must:", failure.Message);
        Assert.Contains($"\n- {message}", failure.Message);
    }

    [TestMethod]
    public void AControlThatIsRight_Passes() => Verify(Fault.None);

    /// <summary>An editor may write with Tab, but not without another way out.</summary>
    [TestMethod]
    [DataRow(Fault.TrapsTab, "Tab: Esc and then Tab do not come out of it")]
    [DataRow(Fault.None, "Tab: Tab does not write in it, but goes on")]
    public void AControlThatWritesTab_NeedsAWayOut(Fault fault, string message)
    {
        var failure = Assert.ThrowsExactly<TestFailedException>(() => ControlContract.Verify(() => new Lever(fault), new ContractOptions { WritesTab = true }));
        Assert.Contains($"\n- {message}", failure.Message);
    }

    [TestMethod]
    public void AButtonThatNobodyCanCount_IsSaid()
    {
        // Another button than the one of the framework.
        var failure = Assert.ThrowsExactly<TestFailedException>(static () => ControlContract.Verify(static () => new Presser(null), s_quiet));
        Assert.Contains("Use the Verify whose function gets a probe", failure.Message);
        ControlContract.Verify(static probe => new Presser(probe.Acted));
    }

    [TestMethod]
    public void AControlOnlyForThePointer_IsFound()
    {
        // It says nothing of what it can do, so the other checks have no question to ask.
        Assert.Contains("Meaning: The pointer can use it, and it has no role", Contract(static () => new Pad(_ => { })));
        Assert.Contains("Meaning: The pointer can use it, and it has no role", Assert.ThrowsExactly<TestFailedException>(static () => ControlContract.Verify(static probe => new Pad(_ => probe.Acted()), s_quiet)).Message);
    }

    [TestMethod]
    public void AFieldThatTakesNoText_IsFound()
    {
        var message = Contract(static () => new DeadField(Role.PasswordBox));
        Assert.Contains("Meaning: A PasswordBox has to say that it is a secret", message);
        Assert.Contains("Actions: The role PasswordBox takes no text from the keyboard", Contract(static () => new DeadField(Role.PasswordBox) { IsSecret = true }));
        Assert.Contains("Actions: The role TextBox takes no text", Contract(static () => new DeadField(Role.TextBox)));
    }

    [TestMethod]
    public void AToggleThatActsThreeTimes_IsFound()
    {
        var message = Assert.ThrowsExactly<TestFailedException>(static () => ControlContract.Verify(static probe => new Tripler(probe), s_quiet)).Message;
        Assert.Contains("Actions: After a click it has acted 3 times, and not once", message);
    }

    [TestMethod]
    public void AToggleWithThreeStates_IsNotTurnedByAHeldKey()
    {
        ControlContract.Verify(static () => new Triple(usesRepeat: false), s_quiet);
        Assert.Contains("Actions: Space, held down, turns it on and off again and again", Contract(static () => new Triple(usesRepeat: true)));
    }

    [TestMethod]
    public void AFaultDeepInside_IsFoundFromRightToLeft()
        => Assert.Contains("RightToLeft: Probe in it is at 2", Contract(static () => new VStack(new Lever(Fault.IsNotMirrored))));

    [TestMethod]
    public void AFieldThatTellsTheSystemTooMuch_IsFound() => Assert.Contains("Secret: The text for an input method shows its secret", Contract(static () => new LooseField()));

    [TestMethod]
    public void WhatOnlyThePictureShows_IsMissedAfterReload()
        => Assert.Contains("Reload: After hot reload it looks another way", Contract(static () => new Pager()));

    [TestMethod]
    public void ANewValueThatAllocates_IsFound()
    {
        var options = s_quiet with { Change = static visual => ((Hoarder)visual).Value++ };
        Assert.Contains("Allocations: A new value allocates", Assert.ThrowsExactly<TestFailedException>(() => ControlContract.Verify(static () => new Hoarder(), options)).Message);
    }

    [TestMethod]
    public void FieldsAndSliders_WithLimits_AreRight()
    {
        ControlContract.Verify(static () => new TextBox { Name = "Host", Text = "melody", IsReadOnly = true });
        ControlContract.Verify(static () => new TextBox { Name = "Host", Text = "melody" });
        ControlContract.Verify(static () => new TextBox { Name = "Drive", MaxLength = 1 });
        ControlContract.Verify(static () => new Knob(1) { Value = 10 });
    }

    [TestMethod]
    public void ACheckThatIsSkipped_DoesNotRun()
    {
        ControlContract.Verify(static () => new Lever(Fault.HidesFocus), new ContractOptions().Skip(ContractCheck.FocusIsSeen, "The test wants it so."));
        Assert.ThrowsExactly<ArgumentException>(static () => new ContractOptions().Skip(ContractCheck.Tab, " "));
        Assert.ThrowsExactly<ArgumentNullException>(static () => ControlContract.Verify((Func<Visual>)null!));
    }

    [TestMethod]
    public void AKnob_MovesWithTheArrows()
    {
        ControlContract.Verify(static () => new Knob(1));
        Assert.Contains("The arrow up does not make its number larger", Assert.ThrowsExactly<TestFailedException>(static () => ControlContract.Verify(static () => new Knob(-1), s_quiet)).Message);
    }

    [TestMethod]
    public void ASecretThatIsTold_IsFound()
        => Assert.Contains("Secret: The tree shows its secret", Assert.ThrowsExactly<TestFailedException>(static () => ControlContract.Verify(static () => new Leaky(), s_quiet)).Message);

    private static string Contract(Func<Visual> create) => Assert.ThrowsExactly<TestFailedException>(() => ControlContract.Verify(create, s_quiet)).Message;

    private static void Verify(Fault fault) => ControlContract.Verify(() => new Lever(fault), s_quiet);

    /// <summary>Something that is on or off. It is right, but for one fault.</summary>
    private sealed partial class Lever : Visual
    {
        private readonly Fault _fault;
        private readonly Probe _mark = new(6, 6) { Fill = ThemeColor.Ink };
        private UITimer? _timer;
        private bool _isKeyDown;

        public Lever(Fault fault)
        {
            _fault = fault;
            Name = fault is Fault.NoName or Fault.NoRole ? null : "Power";
            AddChild(_mark);
        }

        [Bindable]
        public partial bool IsOn { get; set; }

        [Bindable]
        private partial bool IsDown { get; set; }

        // A press gives the keyboard, and with this fault only Tab does.
        protected internal override bool IsPointerTarget => _fault != Fault.AllocatesWithoutFocus;

        protected internal override bool IsFocusable => _fault != Fault.NoFocus;

        protected override void OnAttached()
        {
            if (_fault is Fault.KeepsATimer or Fault.KeepsATimerForOnce)
            {
                _timer = new UITimer(TimeSpan.FromSeconds(1), static () => { }) { IsRepeating = _fault == Fault.KeepsATimer };
                _timer.Start();
            }
            else if (_fault == Fault.ActsWhenDisabled)
            {
                // A handler around it does not know that it is disabled.
                Parent!.OnPreviewKeyDown((_, ref e) => IsOn ^= e.Key == Key.Space && !IsEnabled);
            }
            else if (_fault == Fault.KeepsItself)
            {
                lock (s_kept)
                {
                    s_kept.Add(this);
                }
            }
        }

        protected internal override void Describe(ref Semantics semantics)
        {
            if (_fault == Fault.NoRole)
            {
                return;
            }

            semantics.Role = Role.Switch;
            semantics.Toggle = _fault == Fault.NoToggle ? SemanticToggle.None : IsOn ? SemanticToggle.On : SemanticToggle.Off;
            semantics.Actions |= SemanticActions.Toggle;
            semantics.States |= IsDown ? SemanticStates.Pressed : SemanticStates.None;
        }

        protected internal override bool OnAction(in SemanticRequest request)
        {
            if (request.Action != SemanticActions.Toggle)
            {
                return base.OnAction(request);
            }

            IsOn ^= _fault != Fault.ToolDoesNothing;
            return true;
        }

        protected internal override void OnPointerPressed(ref PointerEvent e)
        {
            CapturePointer();
            (IsDown, e.IsHandled) = (true, true);
            IsOn ^= _fault == Fault.ActsOnPress;
        }

        protected internal override void OnPointerMoved(ref PointerEvent e)
        {
            if (_fault == Fault.Allocates)
            {
                s_last = new byte[100];
            }
        }

        protected internal override void OnPointerReleased(ref PointerEvent e)
        {
            IsOn ^= _fault != Fault.ActsOnPress && IsDown && e.IsInside;
            IsDown = false;
        }

        protected internal override void OnPointerCanceled() => IsDown = _fault == Fault.StaysPressed;

        protected internal override void OnKeyDown(ref KeyEvent e)
        {
            var isTurn = e.Key == Key.Space && _fault != Fault.NoSpace;
            if (isTurn && (!_isKeyDown || _fault == Fault.RepeatedKeyPressesAgain))
            {
                IsOn = !IsOn;
            }

            _isKeyDown |= isTurn;
            if (_fault == Fault.FailsAtAKey && e.Key == Key.Home)
            {
                throw new NotSupportedException("Home");
            }

            e.IsHandled = isTurn || (_fault == Fault.TrapsTab && e.Key == Key.Tab) || (_fault == Fault.UsesEscape && e.Key == Key.Escape)
                || (_fault == Fault.UsesUnknownKeys && (e.Modifiers & KeyModifiers.Control) != 0);
        }

        protected internal override void OnKeyUp(ref KeyEvent e) => _isKeyDown &= e.Key != Key.Space;

        protected internal override void OnFocusLost()
        {
            if (_fault == Fault.AllocatesWithoutFocus)
            {
                s_last = new byte[1000];
            }
        }

        protected internal override void OnReloaded(Visual old)
        {
            if (old is Lever lever && _fault != Fault.ForgetsAtReload)
            {
                IsOn = lever.IsOn;
            }
        }

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            context.Measure(_mark, new LayoutConstraints(new SizeF64(6, 6)));
            return new SizeHints(new SizeF64(_fault == Fault.GrowsWithTheScale ? 40 * Window!.Scale : 40, 20));
        }

        protected override void OnArrange(ArrangeContext context)
        {
            // The framework mirrors each place, so a control that does it too is wrong.
            var isMirroredTwice = IsRightToLeft && _fault == Fault.IsNotMirrored;
            context.Arrange(_mark, RectF64.FromSize(isMirroredTwice ? Size.Width - 8 : 2, 7, 6, 6));
        }

        protected override void OnRender(DrawContext context)
        {
            context.Fill(context.Bounds, 4, !IsEffectivelyEnabled ? ThemeColor.Line : IsOn ? ThemeColor.Accent : ThemeColor.InkFaint);
            if (IsFocused && Window!.IsFocusVisible && _fault != Fault.HidesFocus)
            {
                context.Fill(RectF64.FromSize(0, 18, 40, 2), ThemeColor.Signal);
            }
        }
    }

    /// <summary>A button that is not the one of the framework.</summary>
    private sealed class Presser : Visual
    {
        private readonly Action? _acted;
        private bool _isDown;

        public Presser(Action? acted) => (Name, _acted) = ("Press", acted);

        protected internal override bool IsPointerTarget => true;

        protected internal override bool IsFocusable => true;

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.Actions) = (Role.Button, semantics.Actions | SemanticActions.Press);

        protected internal override bool OnAction(in SemanticRequest request)
        {
            if (request.Action == SemanticActions.Press)
            {
                _acted?.Invoke();
                return true;
            }

            return base.OnAction(request);
        }

        protected internal override void OnPointerPressed(ref PointerEvent e)
        {
            CapturePointer();
            (_isDown, e.IsHandled) = (true, true);
        }

        protected internal override void OnPointerReleased(ref PointerEvent e)
        {
            if (_isDown && e.IsInside)
            {
                _acted?.Invoke();
            }

            _isDown = false;
        }

        protected internal override void OnPointerCanceled() => _isDown = false;

        protected internal override void OnKeyDown(ref KeyEvent e)
        {
            if (e.Key is Key.Enter or Key.Space)
            {
                e.IsHandled = true;
                if (!e.IsRepeat)
                {
                    _acted?.Invoke();
                }
            }
        }

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(40, 20));

        protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, !IsEffectivelyEnabled ? ThemeColor.Line : IsFocused && Window!.IsFocusVisible ? ThemeColor.Signal : ThemeColor.Accent);
    }

    /// <summary>A number from 0 to 10.</summary>
    private sealed partial class Knob : Visual
    {
        private readonly int _direction;

        public Knob(int direction) => (_direction, Name) = (direction, "Gain");

        [Bindable]
        public partial int Value { get; set; }

        protected internal override bool IsPointerTarget => true;

        protected internal override bool IsFocusable => true;

        protected internal override void Describe(ref Semantics semantics)
        {
            (semantics.Role, semantics.Range) = (Role.Slider, new SemanticRange(Value, 0, 10, 1));
            semantics.Actions |= SemanticActions.Increase | SemanticActions.Decrease;
        }

        protected internal override bool OnAction(in SemanticRequest request)
            => request.Action switch
            {
                SemanticActions.Increase => Move(1),
                SemanticActions.Decrease => Move(-1),
                _ => base.OnAction(request),
            };

        protected internal override void OnKeyDown(ref KeyEvent e)
        {
            var way = e.Key switch { Key.Up or Key.Right => _direction, Key.Down or Key.Left => -_direction, _ => 0 };
            e.IsHandled = way != 0 && Move(way);
        }

        protected internal override void OnReloaded(Visual old) => Value = (old as Knob)?.Value ?? 0;

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(40, 20));

        protected override void OnRender(DrawContext context) => context.Fill(RectF64.FromSize(0, 0, 10 + (3 * Value), 20), !IsEffectivelyEnabled ? ThemeColor.Line : IsFocused && Window!.IsFocusVisible ? ThemeColor.Signal : ThemeColor.Accent);

        private bool Move(int by)
        {
            Value = Math.Clamp(Value + by, 0, 10);
            return true;
        }
    }

    /// <summary>A password that somebody shows elsewhere.</summary>
    private sealed class Leaky : Visual
    {
        public Leaky() => Name = "Password";

        protected internal override void Describe(ref Semantics semantics)
        {
            (semantics.Role, semantics.IsSecret) = (Role.PasswordBox, true);
            semantics.Actions |= SemanticActions.SetValue;
        }

        protected internal override bool OnAction(in SemanticRequest request)
        {
            if (request.Action != SemanticActions.SetValue)
            {
                return base.OnAction(request);
            }

            Window!.Title = request.Value!;
            return true;
        }
    }

    /// <summary>Uses a press and tells nobody.</summary>
    private sealed class Pad(Action<PointF64> pressed) : Visual
    {
        protected internal override bool IsPointerTarget => true;

        protected internal override void OnPointerPressed(ref PointerEvent e)
        {
            pressed(e.PositionInWindow);
            e.IsHandled = true;
        }

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(40, 20));
    }

    /// <summary>A field that nobody can write in.</summary>
    private sealed class DeadField : Visual
    {
        private readonly Role _role;

        public DeadField(Role role) => (_role, Name) = (role, "Dead");

        public bool IsSecret { get; init; }

        protected internal override bool IsFocusable => true;

        protected internal override void Describe(ref Semantics semantics)
        {
            (semantics.Role, semantics.Value, semantics.IsSecret) = (_role, "text", IsSecret);
            semantics.Actions |= SemanticActions.SetValue;
        }

        protected internal override bool OnAction(in SemanticRequest request) => request.Action == SemanticActions.SetValue || base.OnAction(request);

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(40, 20));

        protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, IsFocused ? ThemeColor.Signal : ThemeColor.InkFaint);
    }

    /// <summary>Turns three times, so in the end it is where it should be.</summary>
    private sealed partial class Tripler : Visual
    {
        private readonly ActionProbe _probe;

        public Tripler(ActionProbe probe) => (_probe, Name) = (probe, "Three");

        [Bindable]
        private partial bool IsOn { get; set; }

        protected internal override bool IsPointerTarget => true;

        protected internal override bool IsFocusable => true;

        protected internal override void Describe(ref Semantics semantics)
        {
            (semantics.Role, semantics.Toggle) = (Role.Switch, IsOn ? SemanticToggle.On : SemanticToggle.Off);
            semantics.Actions |= SemanticActions.Toggle;
        }

        protected internal override bool OnAction(in SemanticRequest request) => request.Action == SemanticActions.Toggle ? Turn() : base.OnAction(request);

        protected internal override void OnPointerReleased(ref PointerEvent e) => Turn();

        protected internal override void OnKeyDown(ref KeyEvent e) => e.IsHandled = e.Key == Key.Space && (e.IsRepeat || Turn());

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(40, 20));

        protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, !IsEffectivelyEnabled ? ThemeColor.Line : IsFocused && Window!.IsFocusVisible ? ThemeColor.Signal : ThemeColor.InkFaint);

        private bool Turn()
        {
            for (var i = 0; i < 3; i++)
            {
                IsOn = !IsOn;
                _probe.Acted();
            }

            return true;
        }
    }

    /// <summary>Off, a part, on, and off again.</summary>
    private sealed partial class Triple : Visual
    {
        private static readonly SemanticToggle[] s_states = [SemanticToggle.Off, SemanticToggle.Mixed, SemanticToggle.On];
        private readonly bool _usesRepeat;

        public Triple(bool usesRepeat) => (_usesRepeat, Name) = (usesRepeat, "All");

        [Bindable]
        private partial int State { get; set; }

        protected internal override bool IsPointerTarget => true;

        protected internal override bool IsFocusable => true;

        protected internal override void Describe(ref Semantics semantics)
        {
            (semantics.Role, semantics.Toggle) = (Role.CheckBox, s_states[State]);
            semantics.Actions |= SemanticActions.Toggle;
        }

        protected internal override bool OnAction(in SemanticRequest request) => request.Action == SemanticActions.Toggle ? Turn() : base.OnAction(request);

        protected internal override void OnPointerClicked(ref PointerEvent e) => Turn();

        protected internal override void OnKeyDown(ref KeyEvent e) => e.IsHandled = e.Key == Key.Space && ((e.IsRepeat && !_usesRepeat) || Turn());

        protected internal override void OnReloaded(Visual old) => State = ((Triple)old).State;

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(40, 20));

        protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, !IsEffectivelyEnabled ? ThemeColor.Line : IsFocused && Window!.IsFocusVisible ? ThemeColor.Signal : ThemeColor.InkFaint);

        private bool Turn()
        {
            State = (State + 1) % s_states.Length;
            return true;
        }
    }

    /// <summary>A password that an input method can read.</summary>
    private sealed partial class LooseField : Visual
    {
        public LooseField() => Name = "Password";

        [Bindable]
        private partial string Text { get; set; } = "";

        protected internal override bool IsFocusable => true;

        protected internal override bool IsTextTarget => true;

        protected internal override TextInputRequest? GetTextInput() => new TextInputRequest { Area = new RectF64(GetPositionInWindow(), Size), TextAround = Text };

        protected internal override void OnTextInput(in TextInputEvent e) => Text += e.Text;

        protected internal override void Describe(ref Semantics semantics)
        {
            (semantics.Role, semantics.IsSecret, semantics.Value) = (Role.PasswordBox, true, new string('•', Text.Length));
            semantics.Actions |= SemanticActions.SetValue;
        }

        protected internal override bool OnAction(in SemanticRequest request)
        {
            if (request.Action != SemanticActions.SetValue)
            {
                return base.OnAction(request);
            }

            Text = request.Value ?? "";
            return true;
        }

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(40, 20));

        protected override void OnRender(DrawContext context) => context.Fill(RectF64.FromSize(0, 0, 10 + Text.Length, 20), IsFocused && Window!.IsFocusVisible ? ThemeColor.Signal : ThemeColor.InkFaint);
    }

    /// <summary>Shows a page that it tells nobody.</summary>
    private sealed partial class Pager : Visual
    {
        [Bindable]
        private partial int Page { get; set; }

        protected internal override bool IsFocusable => true;

        protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.ScrollArea;

        protected internal override void OnKeyDown(ref KeyEvent e)
        {
            if (e.Key == Key.PageDown)
            {
                (Page, e.IsHandled) = (Page + 1, true);
            }
        }

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(60, 20));

        protected override void OnRender(DrawContext context) => context.Fill(RectF64.FromSize(0, 0, 10 + (Page * 10), 20), IsFocused && Window!.IsFocusVisible ? ThemeColor.Signal : ThemeColor.InkFaint);
    }

    /// <summary>Its value costs memory.</summary>
    private sealed class Hoarder : Visual
    {
        public int Value
        {
            get;
            set
            {
                field = value;
                s_last = new byte[4096];
            }
        }

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(40, 20));
    }
}
