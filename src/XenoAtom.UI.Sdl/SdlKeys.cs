// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>The keys of SDL.</summary>
internal static class SdlKeys
{
    /// <summary>
    /// Gets whether SDL has let go of Alt itself, because the window has just lost the keyboard. The user still holds it, such as on the way to another window with Alt and
    /// Tab, and a press of Alt alone goes to the menu bar. The other keys come up, so that nothing stays pressed.
    /// </summary>
    /// <param name="e">The key.</param>
    /// <param name="isMacOS">On macOS, no modifier has a code of the keyboard, also when the user lets go of it.</param>
    public static bool IsAltLetGoBySdl(in SDL.KeyboardEvent e, bool isMacOS) => !isMacOS && e is { Down: false, Raw: 0, Scancode: SDL.Scancode.LAlt or SDL.Scancode.RAlt };

    /// <summary>Gets a key by its meaning. SDL gives the character without Shift, a digit for the upper row of a French keyboard, and a letter of ASCII for a Russian one.</summary>
    /// <param name="key">The key of SDL.</param>
    /// <param name="hasDigits">Whether the number pad writes digits: Num Lock is on, or the keyboard has none, as on a Mac.</param>
    public static Key GetKey(SDL.Keycode key, bool hasDigits = true) => key switch
    {
        >= SDL.Keycode.A and <= SDL.Keycode.Z => Key.A + (int)(key - SDL.Keycode.A),
        >= SDL.Keycode.Alpha0 and <= SDL.Keycode.Alpha9 => Key.D0 + (int)(key - SDL.Keycode.Alpha0),
        >= SDL.Keycode.F1 and <= SDL.Keycode.F12 => Key.F1 + (int)(key - SDL.Keycode.F1),
        >= SDL.Keycode.F13 and <= SDL.Keycode.F24 => Key.F13 + (int)(key - SDL.Keycode.F13),
        >= SDL.Keycode.Kp1 and <= SDL.Keycode.KpPeriod => GetNumberPadKey(key, hasDigits),
        SDL.Keycode.Return or SDL.Keycode.KpEnter => Key.Enter,
        SDL.Keycode.Escape => Key.Escape,
        SDL.Keycode.Space => Key.Space,
        SDL.Keycode.Tab => Key.Tab,
        SDL.Keycode.Backspace => Key.Backspace,
        SDL.Keycode.Delete => Key.Delete,
        SDL.Keycode.Insert => Key.Insert,
        SDL.Keycode.Home => Key.Home,
        SDL.Keycode.End => Key.End,
        SDL.Keycode.Pageup => Key.PageUp,
        SDL.Keycode.Pagedown => Key.PageDown,
        SDL.Keycode.Left => Key.Left,
        SDL.Keycode.Up => Key.Up,
        SDL.Keycode.Right => Key.Right,
        SDL.Keycode.Down => Key.Down,
        SDL.Keycode.Application or SDL.Keycode.Menu => Key.Menu,
        SDL.Keycode.Plus or SDL.Keycode.KpPlus => Key.Plus,
        SDL.Keycode.Minus or SDL.Keycode.KpMinus => Key.Minus,
        SDL.Keycode.Equals or SDL.Keycode.KpEquals => Key.Equal,
        SDL.Keycode.Comma => Key.Comma,
        SDL.Keycode.Period => Key.Period,
        SDL.Keycode.Slash or SDL.Keycode.KpDivide => Key.Slash,
        SDL.Keycode.Backslash => Key.Backslash,
        SDL.Keycode.Semicolon => Key.Semicolon,
        SDL.Keycode.Apostrophe => Key.Quote,
        SDL.Keycode.Grave => Key.Backquote,
        SDL.Keycode.LeftBracket => Key.BracketLeft,
        SDL.Keycode.RightBracket => Key.BracketRight,
        _ => Key.None,
    };

    /// <summary>Gets a key by its place. A scancode is the place on the keyboard, for each layout.</summary>
    public static PhysicalKey GetPhysicalKey(SDL.Scancode code) => code switch
    {
        >= SDL.Scancode.A and <= SDL.Scancode.Z => PhysicalKey.A + (code - SDL.Scancode.A),
        >= SDL.Scancode.Alpha1 and <= SDL.Scancode.Alpha9 => PhysicalKey.D1 + (code - SDL.Scancode.Alpha1),
        SDL.Scancode.Alpha0 => PhysicalKey.D0,
        >= SDL.Scancode.F1 and <= SDL.Scancode.F12 => PhysicalKey.F1 + (code - SDL.Scancode.F1),
        >= SDL.Scancode.F13 and <= SDL.Scancode.F24 => PhysicalKey.F13 + (code - SDL.Scancode.F13),
        >= SDL.Scancode.Kp1 and <= SDL.Scancode.Kp9 => PhysicalKey.NumPad1 + (code - SDL.Scancode.Kp1),
        SDL.Scancode.Kp0 => PhysicalKey.NumPad0,
        SDL.Scancode.KpPlus => PhysicalKey.NumPadAdd,
        SDL.Scancode.KpMinus => PhysicalKey.NumPadSubtract,
        SDL.Scancode.KpMultiply => PhysicalKey.NumPadMultiply,
        SDL.Scancode.KpDivide => PhysicalKey.NumPadDivide,
        SDL.Scancode.KpPeriod => PhysicalKey.NumPadDecimal,
        SDL.Scancode.KpEquals => PhysicalKey.NumPadEqual,
        SDL.Scancode.KpEnter => PhysicalKey.NumPadEnter,
        SDL.Scancode.Return => PhysicalKey.Enter,
        SDL.Scancode.Escape => PhysicalKey.Escape,
        SDL.Scancode.Backspace => PhysicalKey.Backspace,
        SDL.Scancode.Tab => PhysicalKey.Tab,
        SDL.Scancode.Space => PhysicalKey.Space,
        SDL.Scancode.Minus => PhysicalKey.Minus,
        SDL.Scancode.Equals => PhysicalKey.Equal,
        SDL.Scancode.Leftbracket => PhysicalKey.BracketLeft,
        SDL.Scancode.Rightbracket => PhysicalKey.BracketRight,

        // One key at the same place. Some keyboards of the ISO form send the second code.
        SDL.Scancode.Backslash or SDL.Scancode.NonUsHash => PhysicalKey.Backslash,
        SDL.Scancode.Semicolon => PhysicalKey.Semicolon,
        SDL.Scancode.Apostrophe => PhysicalKey.Quote,
        SDL.Scancode.Grave => PhysicalKey.Backquote,
        SDL.Scancode.Comma => PhysicalKey.Comma,
        SDL.Scancode.Period => PhysicalKey.Period,
        SDL.Scancode.Slash => PhysicalKey.Slash,
        SDL.Scancode.NonUsBackSlash => PhysicalKey.IntlBackslash,
        SDL.Scancode.International1 => PhysicalKey.IntlRo,
        SDL.Scancode.International2 => PhysicalKey.KanaMode,
        SDL.Scancode.International3 => PhysicalKey.IntlYen,
        SDL.Scancode.International4 => PhysicalKey.Convert,
        SDL.Scancode.International5 => PhysicalKey.NonConvert,
        SDL.Scancode.Lang1 => PhysicalKey.Lang1,
        SDL.Scancode.Lang2 => PhysicalKey.Lang2,
        SDL.Scancode.Capslock => PhysicalKey.CapsLock,
        SDL.Scancode.NumLockClear => PhysicalKey.NumLock,
        SDL.Scancode.Scrolllock => PhysicalKey.ScrollLock,
        SDL.Scancode.Printscreen => PhysicalKey.PrintScreen,
        SDL.Scancode.Pause => PhysicalKey.Pause,
        SDL.Scancode.Insert => PhysicalKey.Insert,
        SDL.Scancode.Delete => PhysicalKey.Delete,
        SDL.Scancode.Home => PhysicalKey.Home,
        SDL.Scancode.End => PhysicalKey.End,
        SDL.Scancode.Pageup => PhysicalKey.PageUp,
        SDL.Scancode.Pagedown => PhysicalKey.PageDown,
        SDL.Scancode.Left => PhysicalKey.Left,
        SDL.Scancode.Up => PhysicalKey.Up,
        SDL.Scancode.Right => PhysicalKey.Right,
        SDL.Scancode.Down => PhysicalKey.Down,
        SDL.Scancode.LShift => PhysicalKey.ShiftLeft,
        SDL.Scancode.RShift => PhysicalKey.ShiftRight,
        SDL.Scancode.LCtrl => PhysicalKey.ControlLeft,
        SDL.Scancode.RCtrl => PhysicalKey.ControlRight,
        SDL.Scancode.LAlt => PhysicalKey.AltLeft,
        SDL.Scancode.RAlt => PhysicalKey.AltRight,
        SDL.Scancode.LGUI => PhysicalKey.SystemLeft,
        SDL.Scancode.RGUI => PhysicalKey.SystemRight,
        SDL.Scancode.Application or SDL.Scancode.Menu => PhysicalKey.Menu,
        _ => PhysicalKey.None,
    };

    public static KeyModifiers GetModifiers(SDL.Keymod modifiers) => GetModifiers(modifiers, OperatingSystem.IsWindows());

    /// <param name="modifiers">The modifiers of SDL.</param>
    /// <param name="isWindows">Whether the left Control and the right Alt together are AltGr.</param>
    public static KeyModifiers GetModifiers(SDL.Keymod modifiers, bool isWindows)
    {
        const SDL.Keymod AltGrOfWindows = SDL.Keymod.LCtrl | SDL.Keymod.RAlt;
        var altGr = KeyModifiers.None;
        if (isWindows && (modifiers & AltGrOfWindows) == AltGrOfWindows)
        {
            altGr = KeyModifiers.AltGr;
            modifiers &= ~AltGrOfWindows;
        }
        else if ((modifiers & SDL.Keymod.Mode) != 0)
        {
            altGr = KeyModifiers.AltGr;
            modifiers &= ~SDL.Keymod.RAlt;
        }

        return altGr
            | ((modifiers & SDL.Keymod.Shift) != 0 ? KeyModifiers.Shift : 0)
            | ((modifiers & SDL.Keymod.Ctrl) != 0 ? KeyModifiers.Control : 0)
            | ((modifiers & SDL.Keymod.Alt) != 0 ? KeyModifiers.Alt : 0)
            | ((modifiers & SDL.Keymod.GUI) != 0 ? KeyModifiers.System : 0);
    }

    public static KeyLocks GetLocks(SDL.Keymod modifiers)
        => ((modifiers & SDL.Keymod.Caps) != 0 ? KeyLocks.Caps : 0)
            | ((modifiers & SDL.Keymod.Num) != 0 ? KeyLocks.Num : 0)
            | ((modifiers & SDL.Keymod.Scroll) != 0 ? KeyLocks.Scroll : 0);

    private static Key GetNumberPadKey(SDL.Keycode key, bool hasDigits) => key switch
    {
        SDL.Keycode.Kp0 => hasDigits ? Key.D0 : Key.Insert,
        SDL.Keycode.Kp1 => hasDigits ? Key.D1 : Key.End,
        SDL.Keycode.Kp2 => hasDigits ? Key.D2 : Key.Down,
        SDL.Keycode.Kp3 => hasDigits ? Key.D3 : Key.PageDown,
        SDL.Keycode.Kp4 => hasDigits ? Key.D4 : Key.Left,
        SDL.Keycode.Kp5 => hasDigits ? Key.D5 : Key.None,
        SDL.Keycode.Kp6 => hasDigits ? Key.D6 : Key.Right,
        SDL.Keycode.Kp7 => hasDigits ? Key.D7 : Key.Home,
        SDL.Keycode.Kp8 => hasDigits ? Key.D8 : Key.Up,
        SDL.Keycode.Kp9 => hasDigits ? Key.D9 : Key.PageUp,
        _ => hasDigits ? Key.Period : Key.Delete,
    };
}
