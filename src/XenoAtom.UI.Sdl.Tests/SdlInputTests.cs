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
    [DataRow(SDL_Keycode.SDLK_A, Key.A)]
    [DataRow(SDL_Keycode.SDLK_Z, Key.Z)]
    [DataRow(SDL_Keycode.SDLK_0, Key.D0)]
    [DataRow(SDL_Keycode.SDLK_9, Key.D9)]
    [DataRow(SDL_Keycode.SDLK_F1, Key.F1)]
    [DataRow(SDL_Keycode.SDLK_F12, Key.F12)]
    [DataRow(SDL_Keycode.SDLK_F13, Key.F13)]
    [DataRow(SDL_Keycode.SDLK_F24, Key.F24)]
    [DataRow(SDL_Keycode.SDLK_KP_ENTER, Key.Enter)]
    [DataRow(SDL_Keycode.SDLK_KP_PLUS, Key.Plus)]
    [DataRow(SDL_Keycode.SDLK_KP_MINUS, Key.Minus)]
    [DataRow(SDL_Keycode.SDLK_APPLICATION, Key.Menu)]
    [DataRow(SDL_Keycode.SDLK_PAGEDOWN, Key.PageDown)]
    [DataRow(SDL_Keycode.SDLK_CAPSLOCK, Key.None)]
    public void Keys_HaveTheirNames(SDL_Keycode key, Key expected) => Assert.AreEqual(expected, SdlKeys.GetKey(key));

    [TestMethod]
    [DataRow(SDL_Keycode.SDLK_KP_0, Key.D0, Key.Insert)]
    [DataRow(SDL_Keycode.SDLK_KP_1, Key.D1, Key.End)]
    [DataRow(SDL_Keycode.SDLK_KP_9, Key.D9, Key.PageUp)]
    [DataRow(SDL_Keycode.SDLK_KP_PERIOD, Key.Period, Key.Delete)]
    public void NumberPad_DependsOnNumLock(SDL_Keycode key, Key withLock, Key withoutLock)
    {
        Assert.AreEqual(withLock, SdlKeys.GetKey(key, hasDigits: true));
        Assert.AreEqual(withoutLock, SdlKeys.GetKey(key, hasDigits: false));
    }

    [TestMethod]
    [DataRow(SDL_Scancode.SDL_SCANCODE_LALT, false, 0, false, true)]
    [DataRow(SDL_Scancode.SDL_SCANCODE_RALT, false, 0, false, true)]
    [DataRow(SDL_Scancode.SDL_SCANCODE_LALT, false, 64, false, false)]
    [DataRow(SDL_Scancode.SDL_SCANCODE_LALT, true, 0, false, false)]
    [DataRow(SDL_Scancode.SDL_SCANCODE_W, false, 0, false, false)]
    [DataRow(SDL_Scancode.SDL_SCANCODE_LALT, false, 0, true, false)]
    public void Alt_ThatSdlLetsGo_IsNotFromTheUser(SDL_Scancode code, bool isDown, int raw, bool isMacOS, bool expected)
        => Assert.AreEqual(expected, SdlKeys.IsAltLetGoBySdl(new SDL_KeyboardEvent { scancode = code, down = isDown, raw = (ushort)raw }, isMacOS));

    // What SDL sends for a place on each keyboard, with its default for SDL_KEYCODE_OPTIONS.
    [TestMethod]
    [DataRow("French", SDL_Scancode.SDL_SCANCODE_Q, 'a', PhysicalKey.Q, Key.A)]
    [DataRow("French", SDL_Scancode.SDL_SCANCODE_A, 'q', PhysicalKey.A, Key.Q)]
    [DataRow("French", SDL_Scancode.SDL_SCANCODE_W, 'z', PhysicalKey.W, Key.Z)]
    [DataRow("French", SDL_Scancode.SDL_SCANCODE_Z, 'w', PhysicalKey.Z, Key.W)]
    [DataRow("French", SDL_Scancode.SDL_SCANCODE_SEMICOLON, 'm', PhysicalKey.Semicolon, Key.M)]
    [DataRow("French", SDL_Scancode.SDL_SCANCODE_M, ',', PhysicalKey.M, Key.Comma)]
    [DataRow("French", SDL_Scancode.SDL_SCANCODE_COMMA, ';', PhysicalKey.Comma, Key.Semicolon)]
    [DataRow("French", SDL_Scancode.SDL_SCANCODE_1, '1', PhysicalKey.D1, Key.D1)]
    [DataRow("French", SDL_Scancode.SDL_SCANCODE_0, '0', PhysicalKey.D0, Key.D0)]
    [DataRow("French", SDL_Scancode.SDL_SCANCODE_APOSTROPHE, '\u00F9', PhysicalKey.Quote, Key.None)]
    [DataRow("French", SDL_Scancode.SDL_SCANCODE_NONUSBACKSLASH, '<', PhysicalKey.IntlBackslash, Key.None)]
    [DataRow("German", SDL_Scancode.SDL_SCANCODE_Y, 'z', PhysicalKey.Y, Key.Z)]
    [DataRow("German", SDL_Scancode.SDL_SCANCODE_Z, 'y', PhysicalKey.Z, Key.Y)]
    [DataRow("German", SDL_Scancode.SDL_SCANCODE_RIGHTBRACKET, '+', PhysicalKey.BracketRight, Key.Plus)]
    [DataRow("German", SDL_Scancode.SDL_SCANCODE_SLASH, '-', PhysicalKey.Slash, Key.Minus)]
    [DataRow("German", SDL_Scancode.SDL_SCANCODE_LEFTBRACKET, '\u00FC', PhysicalKey.BracketLeft, Key.None)]
    [DataRow("German", SDL_Scancode.SDL_SCANCODE_NONUSHASH, '#', PhysicalKey.Backslash, Key.None)]
    [DataRow("Japanese", SDL_Scancode.SDL_SCANCODE_LEFTBRACKET, '@', PhysicalKey.BracketLeft, Key.None)]
    [DataRow("Japanese", SDL_Scancode.SDL_SCANCODE_RIGHTBRACKET, '[', PhysicalKey.BracketRight, Key.BracketLeft)]
    [DataRow("Japanese", SDL_Scancode.SDL_SCANCODE_BACKSLASH, ']', PhysicalKey.Backslash, Key.BracketRight)]
    [DataRow("Japanese", SDL_Scancode.SDL_SCANCODE_INTERNATIONAL1, '\\', PhysicalKey.IntlRo, Key.Backslash)]
    [DataRow("Japanese", SDL_Scancode.SDL_SCANCODE_INTERNATIONAL3, '\u00A5', PhysicalKey.IntlYen, Key.None)]
    [DataRow("Japanese", SDL_Scancode.SDL_SCANCODE_INTERNATIONAL4, '\0', PhysicalKey.Convert, Key.None)]
    [DataRow("Japanese", SDL_Scancode.SDL_SCANCODE_INTERNATIONAL5, '\0', PhysicalKey.NonConvert, Key.None)]
    [DataRow("Japanese", SDL_Scancode.SDL_SCANCODE_INTERNATIONAL2, '\0', PhysicalKey.KanaMode, Key.None)]
    [Timeout(Timeout)]
    public void Keyboards_HaveMeaningAndPlace(string keyboard, SDL_Scancode code, char character, PhysicalKey place, Key meaning)
    {
        using var window = new RecordedWindow();
        var e = window.CreateKey(SDL_EventType.SDL_EVENT_KEY_DOWN, code, (SDL_Keycode)character);
        window.Push(e);
        var input = window.TakeOne();
        Assert.AreEqual((InputEventKind.KeyDown, meaning, place), (input.Kind, input.Key, input.PhysicalKey), keyboard);
    }

    [TestMethod]
    public void PhysicalKeys_AreAllThere()
    {
        var keys = Enum.GetValues<SDL_Scancode>().Select(SdlKeys.GetPhysicalKey).ToHashSet();
        foreach (var key in Enum.GetValues<PhysicalKey>())
        {
            Assert.Contains(key, keys);
        }

        // The ends of the ranges.
        Assert.AreEqual(PhysicalKey.D9, SdlKeys.GetPhysicalKey(SDL_Scancode.SDL_SCANCODE_9));
        Assert.AreEqual(PhysicalKey.D0, SdlKeys.GetPhysicalKey(SDL_Scancode.SDL_SCANCODE_0));
        Assert.AreEqual(PhysicalKey.NumPad9, SdlKeys.GetPhysicalKey(SDL_Scancode.SDL_SCANCODE_KP_9));
        Assert.AreEqual(PhysicalKey.F24, SdlKeys.GetPhysicalKey(SDL_Scancode.SDL_SCANCODE_F24));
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
        Assert.AreEqual(KeyModifiers.Shift | KeyModifiers.System, SdlKeys.GetModifiers(SDL_Keymod.SDL_KMOD_RSHIFT | SDL_Keymod.SDL_KMOD_LGUI | SDL_Keymod.SDL_KMOD_CAPS));
        Assert.AreEqual(KeyModifiers.Control | KeyModifiers.Alt, SdlKeys.GetModifiers(SDL_Keymod.SDL_KMOD_LCTRL | SDL_Keymod.SDL_KMOD_LALT));
        Assert.AreEqual(KeyLocks.Caps | KeyLocks.Num, SdlKeys.GetLocks(SDL_Keymod.SDL_KMOD_CAPS | SDL_Keymod.SDL_KMOD_NUM | SDL_Keymod.SDL_KMOD_RSHIFT));
        Assert.AreEqual(KeyLocks.Scroll, SdlKeys.GetLocks(SDL_Keymod.SDL_KMOD_SCROLL));
    }

    [TestMethod]
    [DataRow(SDL_Keymod.SDL_KMOD_LCTRL | SDL_Keymod.SDL_KMOD_RALT, true, KeyModifiers.AltGr)]
    [DataRow(SDL_Keymod.SDL_KMOD_LCTRL | SDL_Keymod.SDL_KMOD_RALT, false, KeyModifiers.Control | KeyModifiers.Alt)]
    [DataRow(SDL_Keymod.SDL_KMOD_LCTRL | SDL_Keymod.SDL_KMOD_RALT | SDL_Keymod.SDL_KMOD_LSHIFT, true, KeyModifiers.AltGr | KeyModifiers.Shift)]
    [DataRow(SDL_Keymod.SDL_KMOD_LCTRL | SDL_Keymod.SDL_KMOD_RALT | SDL_Keymod.SDL_KMOD_RCTRL, true, KeyModifiers.AltGr | KeyModifiers.Control)]
    [DataRow(SDL_Keymod.SDL_KMOD_RALT, true, KeyModifiers.Alt)]
    [DataRow(SDL_Keymod.SDL_KMOD_MODE, false, KeyModifiers.AltGr)]
    [DataRow(SDL_Keymod.SDL_KMOD_MODE | SDL_Keymod.SDL_KMOD_RALT, false, KeyModifiers.AltGr)]
    [DataRow(SDL_Keymod.SDL_KMOD_MODE | SDL_Keymod.SDL_KMOD_LCTRL, false, KeyModifiers.AltGr | KeyModifiers.Control)]
    public void AltGr_IsNotControlAndAlt(SDL_Keymod modifiers, bool isWindows, KeyModifiers expected) => Assert.AreEqual(expected, SdlKeys.GetModifiers(modifiers, isWindows));

    [TestMethod]
    [Timeout(Timeout)]
    public void Time_IsOnTheClockOfTheApplication()
    {
        using var window = new RecordedWindow();
        var e = window.CreateMotion(1, 1);
        e.motion.timestamp = SDL_GetTicksNS();
        var before = window.Now;
        window.Push(e);
        var now = window.TakeOne().Time;
        Assert.IsLessThan(TimeSpan.FromSeconds(5), (now - before).Duration());

        // An earlier one, and one from the future.
        e.motion.timestamp /= 2;
        window.Push(e);
        Assert.IsLessThan(now, window.TakeOne().Time);
        e.motion.timestamp = SDL_GetTicksNS() + 60_000_000_000;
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
        motion.motion.state = (SDL_MouseButtonFlags)0b11000;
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
        foreach (var direction in new[] { SDL_MouseWheelDirection.SDL_MOUSEWHEEL_NORMAL, SDL_MouseWheelDirection.SDL_MOUSEWHEEL_FLIPPED })
        {
            var e = default(SDL_Event);
            e.wheel.type = SDL_EventType.SDL_EVENT_MOUSE_WHEEL;
            (e.wheel.windowID, e.wheel.x, e.wheel.y, e.wheel.mouse_x, e.wheel.mouse_y, e.wheel.direction) = (window.Id, 0.5f, -0.25f, 10, 20, direction);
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
        window.PushFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, 0.5f, 0.25f);

        // What SDL makes of a finger, a mouse and a pen.
        window.PushButton(1, true, which: uint.MaxValue);
        window.PushButton(1, true, which: uint.MaxValue - 1);
        window.PushFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, 0.5f, 0.25f, touch: ulong.MaxValue);
        window.PushFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, 0.5f, 0.25f, touch: ulong.MaxValue - 1);
        var down = window.TakeOne();
        Assert.AreEqual((InputEventKind.PointerPressed, PointerKind.Touch, 7L, PointerButton.Left, PointerButtons.Left), (down.Kind, down.PointerKind, down.PointerId, down.Button, down.HeldButtons));
        Assert.AreEqual(new PointF64(100, 25), down.Position);
        Assert.AreEqual(0.75f, down.Pressure);

        window.PushFinger(SDL_EventType.SDL_EVENT_FINGER_UP, 0.5f, 0.25f);
        window.PushFinger(SDL_EventType.SDL_EVENT_FINGER_CANCELED, 0.5f, 0.25f);
        CollectionAssert.AreEqual(
            new[] { InputEventKind.PointerReleased, InputEventKind.PointerLeft, InputEventKind.PointerCanceled },
            window.Take().Select(static input => input.Kind).ToArray());
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void PenPressureIsPerPointer()
    {
        using var window = new RecordedWindow();
        var e = default(SDL_Event);
        e.paxis.type = SDL_EventType.SDL_EVENT_PEN_AXIS;
        (e.paxis.windowID, e.paxis.which, e.paxis.axis, e.paxis.value) = (window.Id, 9, SDL_PenAxis.SDL_PEN_AXIS_PRESSURE, 0.5f);
        window.Push(e);
        e = default;
        e.pmotion.type = SDL_EventType.SDL_EVENT_PEN_MOTION;
        (e.pmotion.windowID, e.pmotion.which) = (window.Id, 10);
        window.Push(e);
        Assert.AreEqual(0f, window.TakeOne().Pressure);
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Pen_HasPressureAndButtons()
    {
        using var window = new RecordedWindow();
        var e = default(SDL_Event);
        e.paxis.type = SDL_EventType.SDL_EVENT_PEN_AXIS;
        (e.paxis.windowID, e.paxis.which, e.paxis.axis, e.paxis.value) = (window.Id, 9, SDL_PenAxis.SDL_PEN_AXIS_PRESSURE, 0.5f);
        window.Push(e);
        e = default;
        e.ptouch.type = SDL_EventType.SDL_EVENT_PEN_DOWN;
        (e.ptouch.windowID, e.ptouch.which, e.ptouch.down) = (window.Id, 9, true);
        window.Push(e);
        e = default;
        e.pbutton.type = SDL_EventType.SDL_EVENT_PEN_BUTTON_DOWN;
        (e.pbutton.windowID, e.pbutton.which, e.pbutton.button, e.pbutton.down, e.pbutton.pen_state) = (window.Id, 9, 1, true, SDL_PenInputFlags.SDL_PEN_INPUT_DOWN);
        window.Push(e);
        e = default;
        e.ptouch.type = SDL_EventType.SDL_EVENT_PEN_UP;
        (e.ptouch.windowID, e.ptouch.which) = (window.Id, 9);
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
        window.PushText(SDL_EventType.SDL_EVENT_TEXT_EDITING, "ka", 2, 0);
        window.Take();
        window.Sink.Texts.Clear();
        var e = default(SDL_Event);
        (e.window.type, e.window.windowID) = (SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST, window.Id);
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
            Assert.AreEqual(shape is CursorShape.Default or CursorShape.None, SdlCursors.GetSystemCursor(shape) == SDL_SystemCursor.SDL_SYSTEM_CURSOR_DEFAULT);
        }

        using var window = new RecordedWindow();
        window.Window.SetCursor(CursorShape.None);
        Assert.IsTrue(SDL_CursorVisible(), "The pointer is not over the window.");
        var e = default(SDL_Event);
        (e.window.type, e.window.windowID) = (SDL_EventType.SDL_EVENT_WINDOW_MOUSE_ENTER, window.Id);
        window.Push(e);
        window.Take();
        Assert.IsFalse(SDL_CursorVisible());
        window.Window.SetCursor(CursorShape.Text);
        window.Push(e);
        window.Take();
        Assert.IsTrue(SDL_CursorVisible());
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void TextInput_StartsMovesAndEnds()
    {
        using var window = new RecordedWindow();
        Assert.IsTrue(window.Platform.Features.HasFlag(PlatformFeatures.TextInput));
        Assert.IsFalse(window.Platform.Features.HasFlag(PlatformFeatures.TextAroundCaret));
        Assert.IsFalse(SDL_TextInputActive(window.Handle));

        var request = new TextInputRequest { Area = new RectF64(10, 20, 110, 36), Caret = 30 };
        window.Window.SetTextInput(request);
        Assert.IsTrue(SDL_TextInputActive(window.Handle));
        AssertArea(request);

        request = request with { Area = new RectF64(10, 40, 110, 56), Caret = 35 };
        window.Window.SetTextInput(request);
        AssertArea(request);
        window.Window.SetTextInput(request with { Kind = TextInputKind.Secret });
        Assert.IsTrue(SDL_TextInputActive(window.Handle));
        window.Window.SetTextInput(null);
        Assert.IsFalse(SDL_TextInputActive(window.Handle));

        void AssertArea(TextInputRequest expected)
        {
            Assert.IsTrue(SDL_GetTextInputArea(window.Handle, out var area, out var caret));
            var (expectedArea, expectedCaret) = SdlText.GetArea(expected, window.UnitsPerPoint);
            Assert.AreEqual((expectedArea.x, expectedArea.y, expectedArea.w, expectedArea.h, expectedCaret), (area.x, area.y, area.w, area.h, caret));
        }
    }

    [TestMethod]
    public void TextArea_IsInTheCoordinatesOfSdl()
    {
        var (area, caret) = SdlText.GetArea(new TextInputRequest { Area = new RectF64(10, 20, 110, 35), Caret = 30 }, 0.5);
        Assert.AreEqual((20, 40, 200, 30, 60), (area.x, area.y, area.w, area.h, caret));
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Text_IsCopied()
    {
        using var window = new RecordedWindow();
        window.PushText(SDL_EventType.SDL_EVENT_TEXT_EDITING, "か", 1, 0);
        window.PushText(SDL_EventType.SDL_EVENT_TEXT_EDITING, "", 0, 0);
        window.PushText(SDL_EventType.SDL_EVENT_TEXT_EDITING, "蚊", -1, -1);
        window.PushText(SDL_EventType.SDL_EVENT_TEXT_INPUT, "蚊😀");

        // The end of a composition that has its result already.
        window.PushText(SDL_EventType.SDL_EVENT_TEXT_EDITING, "", 0, 0);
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
            var id = SDL_GetWindowID(platform.Window);
            platform.Press(5, 5);
            var e = default(SDL_Event);
            e.wheel.type = SDL_EventType.SDL_EVENT_MOUSE_WHEEL;
            (e.wheel.windowID, e.wheel.y, e.wheel.mouse_x, e.wheel.mouse_y) = (id, -2, 5, 5);
            PlayedPlatform.Push(e);
            e = default;
            (e.key.type, e.key.windowID, e.key.scancode, e.key.key, e.key.down) = (SDL_EventType.SDL_EVENT_KEY_DOWN, id, SDL_Scancode.SDL_SCANCODE_RIGHTBRACKET, SDL_Keycode.SDLK_PLUS, true);
            PlayedPlatform.Push(e);
            platform.PushText("é"u8);
            yield return () =>
            {
                platform.Wake();
                return Volatile.Read(ref probe.Text) is not null;
            };
        }
    }

    [TestMethod]
    [Timeout(Timeout)]
    public void Input_AllocatesNothing()
    {
        using var window = new RecordedWindow();
        window.Sink.IsRecording = false;
        var key = window.CreateKey(SDL_EventType.SDL_EVENT_KEY_DOWN, SDL_Scancode.SDL_SCANCODE_A, SDL_Keycode.SDLK_A);
        var motion = window.CreateMotion(3, 4);
        var wheel = default(SDL_Event);
        wheel.wheel.type = SDL_EventType.SDL_EVENT_MOUSE_WHEEL;
        (wheel.wheel.windowID, wheel.wheel.y) = (window.Id, 1);
        Turn();
        var bytes = GC.GetAllocatedBytesForCurrentThread();
        Turn();
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - bytes);
        Assert.AreEqual(600, window.Sink.Count);

        void Turn()
        {
            for (var i = 0; i < 100; i++)
            {
                SDL_PushEvent(ref key);
                SDL_PushEvent(ref motion);
                SDL_PushEvent(ref wheel);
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
            SDL_SetHint(SDL_HINT_VIDEO_DRIVER, "dummy");
            Platform = Desktop.Software;
            Platform.Start(this);
            Window = Platform.Create(new WindowRequest { Title = "Test", Size = new SizeF64(200, 100) }, Sink);
            Handle = ((SdlWindow)Window).NativeWindow;
            Id = SDL_GetWindowID(Handle);
            Take();
        }

        public ApplicationInfo Application { get; } = new();

        public TimeProvider TimeProvider => Application.TimeProvider;

        public IWindowPlatform Platform { get; }

        public IPlatformWindow Window { get; }

        public RecordingSink Sink { get; } = new();

        public SDL_Window Handle { get; }

        public uint Id { get; }

        public double UnitsPerPoint => ((SdlWindow)Window).UnitsPerPoint;

        public TimeSpan Now => ApplicationInfo.GetTime(TimeProvider);

        public void Push(SDL_Event e) => PlayedPlatform.Push(e);

        public SDL_Event CreateMotion(float x, float y)
        {
            var e = default(SDL_Event);
            e.motion.type = SDL_EventType.SDL_EVENT_MOUSE_MOTION;
            (e.motion.windowID, e.motion.x, e.motion.y) = (Id, x, y);
            return e;
        }

        public SDL_Event CreateKey(SDL_EventType type, SDL_Scancode code, SDL_Keycode key)
        {
            var e = default(SDL_Event);
            (e.key.type, e.key.windowID, e.key.scancode, e.key.key, e.key.down) = (type, Id, code, key, type == SDL_EventType.SDL_EVENT_KEY_DOWN);
            return e;
        }

        public void PushButton(byte button, bool isDown, uint which = 0)
        {
            var e = default(SDL_Event);
            e.button.type = isDown ? SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN : SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP;
            (e.button.windowID, e.button.which, e.button.button, e.button.down) = (Id, which, button, isDown);
            Push(e);
        }

        public void PushFinger(SDL_EventType type, float x, float y, ulong touch = 3)
        {
            var e = default(SDL_Event);
            (e.tfinger.type, e.tfinger.windowID, e.tfinger.touchID, e.tfinger.fingerID) = (type, Id, touch, 7);
            (e.tfinger.x, e.tfinger.y, e.tfinger.pressure) = (x, y, 0.75f);
            Push(e);
        }

        public unsafe void PushText(SDL_EventType type, string text, int start = 0, int length = 0)
        {
            var pointer = Marshal.StringToCoTaskMemUTF8(text);
            _texts.Add(pointer);
            var e = default(SDL_Event);
            if (type == SDL_EventType.SDL_EVENT_TEXT_INPUT)
            {
                (e.text.type, e.text.windowID) = (type, Id);
                e.text.text = (byte*)pointer;
            }
            else
            {
                (e.edit.type, e.edit.windowID, e.edit.start, e.edit.length) = (type, Id, start, length);
                e.edit.text = (byte*)pointer;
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
            SDL_ResetHint(SDL_HINT_VIDEO_DRIVER);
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
