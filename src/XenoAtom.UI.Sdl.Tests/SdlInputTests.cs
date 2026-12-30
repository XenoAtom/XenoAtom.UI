// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Tests;

[TestClass]
public sealed class SdlInputTests
{
    private const int Timeout = 8_000;

    [TestMethod]
    [DataRow(SDL.Keycode.A, Key.A)]
    [DataRow(SDL.Keycode.Z, Key.Z)]
    [DataRow(SDL.Keycode.Alpha0, Key.D0)]
    [DataRow(SDL.Keycode.Alpha9, Key.D9)]
    [DataRow(SDL.Keycode.F1, Key.F1)]
    [DataRow(SDL.Keycode.F12, Key.F12)]
    [DataRow(SDL.Keycode.F13, Key.F13)]
    [DataRow(SDL.Keycode.F24, Key.F24)]
    [DataRow(SDL.Keycode.KpEnter, Key.Enter)]
    [DataRow(SDL.Keycode.KpPlus, Key.Plus)]
    [DataRow(SDL.Keycode.KpMinus, Key.Minus)]
    [DataRow(SDL.Keycode.Application, Key.Menu)]
    [DataRow(SDL.Keycode.Pagedown, Key.PageDown)]
    [DataRow(SDL.Keycode.Capslock, Key.None)]
    internal void Keys_HaveTheirNames(SDL.Keycode key, Key expected) => Assert.AreEqual(expected, SdlKeys.GetKey(key));

    [TestMethod]
    [DataRow(SDL.Keycode.Kp0, Key.D0, Key.Insert)]
    [DataRow(SDL.Keycode.Kp1, Key.D1, Key.End)]
    [DataRow(SDL.Keycode.Kp9, Key.D9, Key.PageUp)]
    [DataRow(SDL.Keycode.KpPeriod, Key.Period, Key.Delete)]
    internal void NumberPad_DependsOnNumLock(SDL.Keycode key, Key withLock, Key withoutLock)
    {
        Assert.AreEqual(withLock, SdlKeys.GetKey(key, hasDigits: true));
        Assert.AreEqual(withoutLock, SdlKeys.GetKey(key, hasDigits: false));
    }

    [TestMethod]
    [DataRow(SDL.Scancode.LAlt, false, 0, false, true)]
    [DataRow(SDL.Scancode.RAlt, false, 0, false, true)]
    [DataRow(SDL.Scancode.LAlt, false, 64, false, false)]
    [DataRow(SDL.Scancode.LAlt, true, 0, false, false)]
    [DataRow(SDL.Scancode.W, false, 0, false, false)]
    [DataRow(SDL.Scancode.LAlt, false, 0, true, false)]
    internal void Alt_ThatSdlLetsGo_IsNotFromTheUser(SDL.Scancode code, bool isDown, int raw, bool isMacOS, bool expected)
        => Assert.AreEqual(expected, SdlKeys.IsAltLetGoBySdl(new SDL.KeyboardEvent { Scancode = code, Down = isDown, Raw = (ushort)raw }, isMacOS));

    // What SDL sends for a place on each keyboard, with its default for SDL_KEYCODE_OPTIONS.
    [TestMethod]
    [DataRow("French", SDL.Scancode.Q, 'a', PhysicalKey.Q, Key.A)]
    [DataRow("French", SDL.Scancode.A, 'q', PhysicalKey.A, Key.Q)]
    [DataRow("French", SDL.Scancode.W, 'z', PhysicalKey.W, Key.Z)]
    [DataRow("French", SDL.Scancode.Z, 'w', PhysicalKey.Z, Key.W)]
    [DataRow("French", SDL.Scancode.Semicolon, 'm', PhysicalKey.Semicolon, Key.M)]
    [DataRow("French", SDL.Scancode.M, ',', PhysicalKey.M, Key.Comma)]
    [DataRow("French", SDL.Scancode.Comma, ';', PhysicalKey.Comma, Key.Semicolon)]
    [DataRow("French", SDL.Scancode.Alpha1, '1', PhysicalKey.D1, Key.D1)]
    [DataRow("French", SDL.Scancode.Alpha0, '0', PhysicalKey.D0, Key.D0)]
    [DataRow("French", SDL.Scancode.Apostrophe, '\u00F9', PhysicalKey.Quote, Key.None)]
    [DataRow("French", SDL.Scancode.NonUsBackSlash, '<', PhysicalKey.IntlBackslash, Key.None)]
    [DataRow("German", SDL.Scancode.Y, 'z', PhysicalKey.Y, Key.Z)]
    [DataRow("German", SDL.Scancode.Z, 'y', PhysicalKey.Z, Key.Y)]
    [DataRow("German", SDL.Scancode.Rightbracket, '+', PhysicalKey.BracketRight, Key.Plus)]
    [DataRow("German", SDL.Scancode.Slash, '-', PhysicalKey.Slash, Key.Minus)]
    [DataRow("German", SDL.Scancode.Leftbracket, '\u00FC', PhysicalKey.BracketLeft, Key.None)]
    [DataRow("German", SDL.Scancode.NonUsHash, '#', PhysicalKey.Backslash, Key.None)]
    [DataRow("Japanese", SDL.Scancode.Leftbracket, '@', PhysicalKey.BracketLeft, Key.None)]
    [DataRow("Japanese", SDL.Scancode.Rightbracket, '[', PhysicalKey.BracketRight, Key.BracketLeft)]
    [DataRow("Japanese", SDL.Scancode.Backslash, ']', PhysicalKey.Backslash, Key.BracketRight)]
    [DataRow("Japanese", SDL.Scancode.International1, '\\', PhysicalKey.IntlRo, Key.Backslash)]
    [DataRow("Japanese", SDL.Scancode.International3, '\u00A5', PhysicalKey.IntlYen, Key.None)]
    [DataRow("Japanese", SDL.Scancode.International4, '\0', PhysicalKey.Convert, Key.None)]
    [DataRow("Japanese", SDL.Scancode.International5, '\0', PhysicalKey.NonConvert, Key.None)]
    [DataRow("Japanese", SDL.Scancode.International2, '\0', PhysicalKey.KanaMode, Key.None)]
    [Timeout(Timeout)]
    internal void Keyboards_HaveMeaningAndPlace(string keyboard, SDL.Scancode code, char character, PhysicalKey place, Key meaning)
    {
        using var window = new RecordedWindow();
        var e = window.CreateKey(SDL.EventType.KeyDown, code, (SDL.Keycode)character);
        window.Push(e);
        var input = window.TakeOne();
        Assert.AreEqual((InputEventKind.KeyDown, meaning, place), (input.Kind, input.Key, input.PhysicalKey), keyboard);
    }

    [TestMethod]
    public void PhysicalKeys_AreAllThere()
    {
        var keys = Enum.GetValues<SDL.Scancode>().Select(SdlKeys.GetPhysicalKey).ToHashSet();
        foreach (var key in Enum.GetValues<PhysicalKey>())
        {
            Assert.Contains(key, keys);
        }

        // The ends of the ranges.
        Assert.AreEqual(PhysicalKey.D9, SdlKeys.GetPhysicalKey(SDL.Scancode.Alpha9));
        Assert.AreEqual(PhysicalKey.D0, SdlKeys.GetPhysicalKey(SDL.Scancode.Alpha0));
        Assert.AreEqual(PhysicalKey.NumPad9, SdlKeys.GetPhysicalKey(SDL.Scancode.Kp9));
        Assert.AreEqual(PhysicalKey.F24, SdlKeys.GetPhysicalKey(SDL.Scancode.F24));
    }

    [TestMethod]
    [Timeout(30_000)]
    public void PressOnTheTitle_EndsAtOnce()
    {
        using var window = new RecordedWindow();
        ((SdlWindow)window.Window).PressTitle(TimeSpan.FromSeconds(1), 30, 10);
        var inputs = window.Take();
        Assert.HasCount(2, inputs);
        Assert.AreEqual((InputEventKind.PointerPressed, PointerButton.Left, new PointF64(30, 10)), (inputs[0].Kind, inputs[0].Button, inputs[0].Position));
        Assert.AreEqual((InputEventKind.PointerCanceled, PointerButton.None, PointerButtons.None), (inputs[1].Kind, inputs[1].Button, inputs[1].HeldButtons));
    }

    [TestMethod]
    public void Modifiers_AreThoseOfBothSides()
    {
        Assert.AreEqual(KeyModifiers.Shift | KeyModifiers.System, SdlKeys.GetModifiers(SDL.Keymod.RShift | SDL.Keymod.LGUI | SDL.Keymod.Caps));
        Assert.AreEqual(KeyModifiers.Control | KeyModifiers.Alt, SdlKeys.GetModifiers(SDL.Keymod.LCtrl | SDL.Keymod.LAlt));
        Assert.AreEqual(KeyLocks.Caps | KeyLocks.Num, SdlKeys.GetLocks(SDL.Keymod.Caps | SDL.Keymod.Num | SDL.Keymod.RShift));
        Assert.AreEqual(KeyLocks.Scroll, SdlKeys.GetLocks(SDL.Keymod.Scroll));
    }

    [TestMethod]
    [DataRow(SDL.Keymod.LCtrl | SDL.Keymod.RAlt, true, KeyModifiers.AltGr)]
    [DataRow(SDL.Keymod.LCtrl | SDL.Keymod.RAlt, false, KeyModifiers.Control | KeyModifiers.Alt)]
    [DataRow(SDL.Keymod.LCtrl | SDL.Keymod.RAlt | SDL.Keymod.LShift, true, KeyModifiers.AltGr | KeyModifiers.Shift)]
    [DataRow(SDL.Keymod.LCtrl | SDL.Keymod.RAlt | SDL.Keymod.RCtrl, true, KeyModifiers.AltGr | KeyModifiers.Control)]
    [DataRow(SDL.Keymod.RAlt, true, KeyModifiers.Alt)]
    [DataRow(SDL.Keymod.Mode, false, KeyModifiers.AltGr)]
    [DataRow(SDL.Keymod.Mode | SDL.Keymod.RAlt, false, KeyModifiers.AltGr)]
    [DataRow(SDL.Keymod.Mode | SDL.Keymod.LCtrl, false, KeyModifiers.AltGr | KeyModifiers.Control)]
    internal void AltGr_IsNotControlAndAlt(SDL.Keymod modifiers, bool isWindows, KeyModifiers expected) => Assert.AreEqual(expected, SdlKeys.GetModifiers(modifiers, isWindows));

    [TestMethod]
    [Timeout(Timeout)]
    public void Time_IsOnTheClockOfTheApplication()
    {
        using var window = new RecordedWindow();
        var e = window.CreateMotion(1, 1);
        e.Motion.Timestamp = SDL.GetTicksNS();
        var before = window.Now;
        window.Push(e);
        var now = window.TakeOne().Time;
        Assert.IsLessThan(TimeSpan.FromSeconds(5), (now - before).Duration());

        // An earlier one, and one from the future.
        e.Motion.Timestamp /= 2;
        window.Push(e);
        Assert.IsLessThan(now, window.TakeOne().Time);
        e.Motion.Timestamp = SDL.GetTicksNS() + 60_000_000_000;
        window.Push(e);
        now = window.TakeOne().Time;
        Assert.IsLessThanOrEqualTo(window.Now, now);
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Mouse_HasItsButtons()
    {
        using var window = new RecordedWindow();
        window.PushButton(1, true);
        window.PushButton(4, true);
        window.PushButton(1, false);
        window.PushButton(5, true);
        window.PushButton(6, true);
        var motion = window.CreateMotion(3, 4);
        motion.Motion.State = (SDL.MouseButtonFlags)0b11000;
        window.Push(motion);
        CollectionAssert.AreEqual(
            new[]
            {
                (InputEventKind.PointerPressed, PointerButton.Left, PointerButtons.Left),
                (InputEventKind.PointerPressed, PointerButton.Back, PointerButtons.Left | PointerButtons.Back),
                (InputEventKind.PointerReleased, PointerButton.Left, PointerButtons.Back),
                (InputEventKind.PointerPressed, PointerButton.Forward, PointerButtons.Back | PointerButtons.Forward),
                (InputEventKind.PointerMoved, PointerButton.None, PointerButtons.Back | PointerButtons.Forward),
            },
            window.Take().Select(static input => (input.Kind, input.Button, input.HeldButtons)).ToArray());
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Wheel_ScrollsToTheLowerEnd()
    {
        using var window = new RecordedWindow();
        foreach (var direction in new[] { SDL.MouseWheelDirection.Normal, SDL.MouseWheelDirection.Flipped })
        {
            var e = default(SDL.Event);
            e.Wheel.Type = SDL.EventType.MouseWheel;
            (e.Wheel.WindowID, e.Wheel.X, e.Wheel.Y, e.Wheel.MouseX, e.Wheel.MouseY, e.Wheel.Direction) = (window.Id, 0.5f, -0.25f, 10, 20, direction);
            window.Push(e);
            var input = window.TakeOne();
            Assert.AreEqual(InputEventKind.PointerScrolled, input.Kind);
            Assert.AreEqual(new ScrollDelta(0.5, 0.25), input.Scroll);
            Assert.AreEqual(new PointF64(10 * window.UnitsPerPoint, 20 * window.UnitsPerPoint), input.Position);
        }
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Finger_ComesOnce()
    {
        using var window = new RecordedWindow();
        window.PushFinger(SDL.EventType.FingerDown, 0.5f, 0.25f);

        // What SDL makes of a finger, a mouse and a pen.
        window.PushButton(1, true, which: uint.MaxValue);
        window.PushButton(1, true, which: uint.MaxValue - 1);
        window.PushFinger(SDL.EventType.FingerDown, 0.5f, 0.25f, touch: ulong.MaxValue);
        window.PushFinger(SDL.EventType.FingerDown, 0.5f, 0.25f, touch: ulong.MaxValue - 1);
        var down = window.TakeOne();
        Assert.AreEqual((InputEventKind.PointerPressed, PointerKind.Touch, 7L, PointerButton.Left, PointerButtons.Left), (down.Kind, down.PointerKind, down.PointerId, down.Button, down.HeldButtons));
        Assert.AreEqual(new PointF64(100, 25), down.Position);
        Assert.AreEqual(0.75f, down.Pressure);

        window.PushFinger(SDL.EventType.FingerUp, 0.5f, 0.25f);
        window.PushFinger(SDL.EventType.FingerCanceled, 0.5f, 0.25f);
        CollectionAssert.AreEqual(
            new[] { InputEventKind.PointerReleased, InputEventKind.PointerLeft, InputEventKind.PointerCanceled },
            window.Take().Select(static input => input.Kind).ToArray());
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void PenPressureIsPerPointer()
    {
        using var window = new RecordedWindow();
        var e = default(SDL.Event);
        e.PAxis.Type = SDL.EventType.PenAxis;
        (e.PAxis.WindowID, e.PAxis.Which, e.PAxis.Axis, e.PAxis.Value) = (window.Id, 9, SDL.PenAxis.Pressure, 0.5f);
        window.Push(e);
        e = default;
        e.PMotion.Type = SDL.EventType.PenMotion;
        (e.PMotion.WindowID, e.PMotion.Which) = (window.Id, 10);
        window.Push(e);
        Assert.AreEqual(0f, window.TakeOne().Pressure);
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Pen_HasPressureAndButtons()
    {
        using var window = new RecordedWindow();
        var e = default(SDL.Event);
        e.PAxis.Type = SDL.EventType.PenAxis;
        (e.PAxis.WindowID, e.PAxis.Which, e.PAxis.Axis, e.PAxis.Value) = (window.Id, 9, SDL.PenAxis.Pressure, 0.5f);
        window.Push(e);
        e = default;
        e.PTouch.Type = SDL.EventType.PenDown;
        (e.PTouch.WindowID, e.PTouch.Which, e.PTouch.Down) = (window.Id, 9, true);
        window.Push(e);
        e = default;
        e.PButton.Type = SDL.EventType.PenButtonDown;
        (e.PButton.WindowID, e.PButton.Which, e.PButton.Button, e.PButton.Down, e.PButton.PenState) = (window.Id, 9, 1, true, SDL.PenInputFlags.Down);
        window.Push(e);
        e = default;
        e.PTouch.Type = SDL.EventType.PenUp;
        (e.PTouch.WindowID, e.PTouch.Which) = (window.Id, 9);
        window.Push(e);
        CollectionAssert.AreEqual(
            new[]
            {
                (InputEventKind.PointerPressed, PointerButton.Left, PointerButtons.Left, 0.5f),
                (InputEventKind.PointerPressed, PointerButton.Right, PointerButtons.Left | PointerButtons.Right, 0.5f),
                (InputEventKind.PointerReleased, PointerButton.Left, PointerButtons.None, 0f),
            },
            window.Take().Select(static input => (input.Kind, input.Button, input.HeldButtons, input.Pressure)).ToArray());
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void LostKeyboard_Cancels()
    {
        using var window = new RecordedWindow();
        window.PushButton(1, true);
        window.PushText(SDL.EventType.TextEditing, "ka", 2, 0);
        window.Take();
        window.Sink.Texts.Clear();
        var e = default(SDL.Event);
        (e.Window.Type, e.Window.WindowID) = (SDL.EventType.WindowFocusLost, window.Id);
        window.Push(e);
        Assert.AreEqual(InputEventKind.PointerCanceled, window.TakeOne().Kind);
        Assert.AreEqual(TextInputEventKind.Cancel, window.Sink.Texts.Single().Kind);

        // Nothing is left to cancel.
        window.Push(e);
        Assert.IsEmpty(window.Take());
        Assert.HasCount(1, window.Sink.Texts);
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Cursor_IsTheOneOfTheWindowUnderThePointer()
    {
        foreach (var shape in Enum.GetValues<CursorShape>())
        {
            Assert.AreEqual(shape is CursorShape.Default or CursorShape.None, SdlCursors.GetSystemCursor(shape) == SDL.SystemCursor.Default);
        }

        using var window = new RecordedWindow();
        window.Window.SetCursor(CursorShape.None);
        Assert.IsTrue(SDL.CursorVisible(), "The pointer is not over the window.");
        var e = default(SDL.Event);
        (e.Window.Type, e.Window.WindowID) = (SDL.EventType.WindowMouseEnter, window.Id);
        window.Push(e);
        window.Take();
        Assert.IsFalse(SDL.CursorVisible());
        window.Window.SetCursor(CursorShape.Text);
        window.Push(e);
        window.Take();
        Assert.IsTrue(SDL.CursorVisible());
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void TextInput_StartsMovesAndEnds()
    {
        using var window = new RecordedWindow();
        Assert.IsTrue(window.Platform.Features.HasFlag(PlatformFeatures.TextInput));
        Assert.IsFalse(window.Platform.Features.HasFlag(PlatformFeatures.TextAroundCaret));
        Assert.IsFalse(SDL.TextInputActive(window.Handle));

        var request = new TextInputRequest { Area = new RectF64(10, 20, 110, 36), Caret = 30 };
        window.Window.SetTextInput(request);
        Assert.IsTrue(SDL.TextInputActive(window.Handle));
        AssertArea(request);

        request = request with { Area = new RectF64(10, 40, 110, 56), Caret = 35 };
        window.Window.SetTextInput(request);
        AssertArea(request);
        window.Window.SetTextInput(request with { Kind = TextInputKind.Secret });
        Assert.IsTrue(SDL.TextInputActive(window.Handle));
        window.Window.SetTextInput(null);
        Assert.IsFalse(SDL.TextInputActive(window.Handle));

        void AssertArea(TextInputRequest expected)
        {
            Assert.IsTrue(SDL.GetTextInputArea(window.Handle, out var area, out var caret));
            var (expectedArea, expectedCaret) = SdlText.GetArea(expected, window.UnitsPerPoint);
            Assert.AreEqual((expectedArea.X, expectedArea.Y, expectedArea.W, expectedArea.H, expectedCaret), (area.X, area.Y, area.W, area.H, caret));
        }
    }

    [TestMethod]
    public void TextArea_IsInTheCoordinatesOfSdl()
    {
        var (area, caret) = SdlText.GetArea(new TextInputRequest { Area = new RectF64(10, 20, 110, 35), Caret = 30 }, 0.5);
        Assert.AreEqual((20, 40, 200, 30, 60), (area.X, area.Y, area.W, area.H, caret));
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Text_IsCopied()
    {
        using var window = new RecordedWindow();
        window.PushText(SDL.EventType.TextEditing, "か", 1, 0);
        window.PushText(SDL.EventType.TextEditing, "", 0, 0);
        window.PushText(SDL.EventType.TextEditing, "蚊", -1, -1);
        window.PushText(SDL.EventType.TextInput, "蚊😀");

        // The end of a composition that has its result already.
        window.PushText(SDL.EventType.TextEditing, "", 0, 0);
        window.Take();
        CollectionAssert.AreEqual(
            new[]
            {
                (TextInputEventKind.Composition, "か", 1),
                (TextInputEventKind.Composition, "", 0),
                (TextInputEventKind.Composition, "蚊", -1),
                (TextInputEventKind.Commit, "蚊😀", 3),
            },
            window.Sink.Texts.Select(static text => (text.Kind, text.Text, text.Caret)).ToArray());
    }

    [TestMethod]
    public void Composition_CountsInUtf16()
    {
        // The emoji is one character of Unicode, and two of .NET.
        var text = SdlText.CreateComposition("a😀bc", 2, 1, default);
        Assert.AreEqual((3, 1), (text.Caret, text.SelectionLength));
        CollectionAssert.AreEqual(
            new[] { new TextCompositionPart(0, 3, false), new TextCompositionPart(3, 1, true), new TextCompositionPart(4, 1, false) },
            text.Parts.ToArray());

        text = SdlText.CreateComposition("😀", 5, 5, default);
        Assert.AreEqual((2, 0), (text.Caret, text.SelectionLength));
        Assert.IsEmpty(text.Parts);
        text = SdlText.CreateComposition("abc", 0, 3, default);
        Assert.AreEqual(new TextCompositionPart(0, 3, true), text.Parts.Single());
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Input_ReachesTheVisuals()
    {
        var probe = new Probe();
        PlayedPlatform.Run(() => new Window("Test") { Content = probe }, Play);
        Assert.AreEqual((Key.Plus, PhysicalKey.BracketRight), (probe.LastKey, probe.LastPlace));
        Assert.AreEqual(2, probe.Scrolled);
        Assert.AreEqual("é", probe.Text);

        IEnumerable<Func<bool>> Play(PlayedPlatform platform)
        {
            var id = SDL.GetWindowID(platform.Window);
            platform.Press(5, 5);
            var e = default(SDL.Event);
            e.Wheel.Type = SDL.EventType.MouseWheel;
            (e.Wheel.WindowID, e.Wheel.Y, e.Wheel.MouseX, e.Wheel.MouseY) = (id, -2, 5, 5);
            PlayedPlatform.Push(e);
            e = default;
            (e.Key.Type, e.Key.WindowID, e.Key.Scancode, e.Key.Key, e.Key.Down) = (SDL.EventType.KeyDown, id, SDL.Scancode.Rightbracket, SDL.Keycode.Plus, true);
            PlayedPlatform.Push(e);
            var text = Marshal.StringToCoTaskMemUTF8("é");
            e = default;
            (e.Text.Type, e.Text.WindowID, e.Text.Text) = (SDL.EventType.TextInput, id, text);
            PlayedPlatform.Push(e);
            yield return () =>
            {
                platform.Wake();
                return Volatile.Read(ref probe.Text) is not null;
            };
            Marshal.FreeCoTaskMem(text);
        }
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Input_AllocatesNothing()
    {
        using var window = new RecordedWindow();
        window.Sink.IsRecording = false;
        var key = window.CreateKey(SDL.EventType.KeyDown, SDL.Scancode.A, SDL.Keycode.A);
        var motion = window.CreateMotion(3, 4);
        var wheel = default(SDL.Event);
        wheel.Wheel.Type = SDL.EventType.MouseWheel;
        (wheel.Wheel.WindowID, wheel.Wheel.Y) = (window.Id, 1);
        Turn();
        var bytes = GC.GetAllocatedBytesForCurrentThread();
        Turn();
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - bytes);
        Assert.AreEqual(600, window.Sink.Count);

        void Turn()
        {
            for (var i = 0; i < 100; i++)
            {
                SDL.PushEvent(ref key);
                SDL.PushEvent(ref motion);
                SDL.PushEvent(ref wheel);
                window.Platform.Wait(mayBlock: false);
            }
        }
    }

    /// <summary>Remembers what it gets.</summary>
    private sealed class Probe : Visual
    {
        public string? Text;

        public Probe() => (HorizontalAlignment, VerticalAlignment) = (HorizontalAlignment.Stretch, VerticalAlignment.Stretch);

        public Key LastKey { get; private set; }

        public PhysicalKey LastPlace { get; private set; }

        public double Scrolled { get; private set; }

        protected internal override bool IsPointerTarget => true;

        protected internal override bool IsFocusable => true;

        protected internal override void OnKeyDown(ref KeyEvent e) => (LastKey, LastPlace) = (e.Key, e.PhysicalKey);

        protected internal override void OnPointerScrolled(ref PointerEvent e) => Scrolled += e.Scroll.Y;

        protected internal override void OnTextInput(in TextInputEvent e) => Volatile.Write(ref Text, e.Text);
    }

    /// <summary>A window of SDL without a display, and what the platform tells about it.</summary>
    internal sealed class RecordedWindow : IPlatformSink, IDisposable
    {
        private readonly List<nint> _texts = [];

        public RecordedWindow()
        {
            SDL.SetHint(SDL.Hints.VideoDriver, "dummy");
            Platform = Desktop.Software;
            Platform.Start(this);
            Window = Platform.Create(new WindowRequest { Title = "Test", Size = new SizeF64(200, 100) }, Sink);
            Handle = ((SdlWindow)Window).NativeWindow;
            Id = SDL.GetWindowID(Handle);
            Take();
        }

        public ApplicationInfo Application { get; } = new();

        public TimeProvider TimeProvider => Application.TimeProvider;

        public IWindowPlatform Platform { get; }

        public IPlatformWindow Window { get; }

        public RecordingSink Sink { get; } = new();

        public nint Handle { get; }

        public uint Id { get; }

        public double UnitsPerPoint => ((SdlWindow)Window).UnitsPerPoint;

        public TimeSpan Now => ApplicationInfo.GetTime(TimeProvider);

        public void Push(SDL.Event e) => PlayedPlatform.Push(e);

        public SDL.Event CreateMotion(float x, float y)
        {
            var e = default(SDL.Event);
            e.Motion.Type = SDL.EventType.MouseMotion;
            (e.Motion.WindowID, e.Motion.X, e.Motion.Y) = (Id, x, y);
            return e;
        }

        public SDL.Event CreateKey(SDL.EventType type, SDL.Scancode code, SDL.Keycode key)
        {
            var e = default(SDL.Event);
            (e.Key.Type, e.Key.WindowID, e.Key.Scancode, e.Key.Key, e.Key.Down) = (type, Id, code, key, type == SDL.EventType.KeyDown);
            return e;
        }

        public void PushButton(byte button, bool isDown, uint which = 0)
        {
            var e = default(SDL.Event);
            e.Button.Type = isDown ? SDL.EventType.MouseButtonDown : SDL.EventType.MouseButtonUp;
            (e.Button.WindowID, e.Button.Which, e.Button.Button, e.Button.Down) = (Id, which, button, isDown);
            Push(e);
        }

        public void PushFinger(SDL.EventType type, float x, float y, ulong touch = 3)
        {
            var e = default(SDL.Event);
            (e.TFinger.Type, e.TFinger.WindowID, e.TFinger.TouchID, e.TFinger.FingerID) = (type, Id, touch, 7);
            (e.TFinger.X, e.TFinger.Y, e.TFinger.Pressure) = (x, y, 0.75f);
            Push(e);
        }

        public void PushText(SDL.EventType type, string text, int start = 0, int length = 0)
        {
            var pointer = Marshal.StringToCoTaskMemUTF8(text);
            _texts.Add(pointer);
            var e = default(SDL.Event);
            if (type == SDL.EventType.TextInput)
            {
                (e.Text.Type, e.Text.WindowID, e.Text.Text) = (type, Id, pointer);
            }
            else
            {
                (e.Edit.Type, e.Edit.WindowID, e.Edit.Text, e.Edit.Start, e.Edit.Length) = (type, Id, pointer, start, length);
            }

            Push(e);
        }

        /// <summary>Handles the events, and gets what has come since the last call.</summary>
        public InputEvent[] Take()
        {
            Platform.Wait(mayBlock: false);
            var inputs = Sink.Inputs.ToArray();
            Sink.Inputs.Clear();
            foreach (var text in _texts)
            {
                // Nobody may read it after the event.
                Marshal.WriteByte(text, 0);
                Marshal.FreeCoTaskMem(text);
            }

            _texts.Clear();
            return inputs;
        }

        public InputEvent TakeOne() => Take().Single();

        public void Stopping()
        {
        }

        public void SettingsChanged(in SystemSettings settings)
        {
        }

        public void Dispose()
        {
            Platform.Dispose();
            SDL.ResetHint(SDL.Hints.VideoDriver);
        }
    }

    internal sealed class RecordingSink : IWindowSink
    {
        public List<InputEvent> Inputs { get; } = [];

        public List<TextInputEvent> Texts { get; } = [];

        public bool IsRecording { get; set; } = true;

        public int Count { get; private set; }

        public void Input(in InputEvent input)
        {
            Count++;
            if (IsRecording)
            {
                Inputs.Add(input);
            }
        }

        public void TextInput(in TextInputEvent input) => Texts.Add(input);

        public void Resized(in WindowMetrics metrics)
        {
        }

        public void StateChanged(WindowState state)
        {
        }

        public void FrameDue(in FrameTiming timing)
        {
        }

        public void FrameShown(long frameId, in FrameTiming timing)
        {
        }

        public void CloseRequested(CloseReason reason)
        {
        }

        public void Exposed()
        {
        }

        public void DrawNow()
        {
        }
    }
}
