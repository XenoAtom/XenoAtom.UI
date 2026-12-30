// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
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
    public static bool IsAltLetGoBySdl(in SDL_KeyboardEvent e, bool isMacOS) => !isMacOS && e is { down: false, raw: 0, scancode: SDL_Scancode.SDL_SCANCODE_LALT or SDL_Scancode.SDL_SCANCODE_RALT };

    /// <summary>Gets a key by its meaning. SDL gives the character without Shift, a digit for the upper row of a French keyboard, and a letter of ASCII for a Russian one.</summary>
    /// <param name="key">The key of SDL.</param>
    /// <param name="hasDigits">Whether the number pad writes digits: Num Lock is on, or the keyboard has none, as on a Mac.</param>
    public static Key GetKey(SDL_Keycode key, bool hasDigits = true) => key switch
    {
        >= SDL_Keycode.SDLK_A and <= SDL_Keycode.SDLK_Z => Key.A + (int)(key - SDL_Keycode.SDLK_A),
        >= SDL_Keycode.SDLK_0 and <= SDL_Keycode.SDLK_9 => Key.D0 + (int)(key - SDL_Keycode.SDLK_0),
        >= SDL_Keycode.SDLK_F1 and <= SDL_Keycode.SDLK_F12 => Key.F1 + (int)(key - SDL_Keycode.SDLK_F1),
        >= SDL_Keycode.SDLK_F13 and <= SDL_Keycode.SDLK_F24 => Key.F13 + (int)(key - SDL_Keycode.SDLK_F13),
        >= SDL_Keycode.SDLK_KP_1 and <= SDL_Keycode.SDLK_KP_PERIOD => GetNumberPadKey(key, hasDigits),
        SDL_Keycode.SDLK_RETURN or SDL_Keycode.SDLK_KP_ENTER => Key.Enter,
        SDL_Keycode.SDLK_ESCAPE => Key.Escape,
        SDL_Keycode.SDLK_SPACE => Key.Space,
        SDL_Keycode.SDLK_TAB => Key.Tab,
        SDL_Keycode.SDLK_BACKSPACE => Key.Backspace,
        SDL_Keycode.SDLK_DELETE => Key.Delete,
        SDL_Keycode.SDLK_INSERT => Key.Insert,
        SDL_Keycode.SDLK_HOME => Key.Home,
        SDL_Keycode.SDLK_END => Key.End,
        SDL_Keycode.SDLK_PAGEUP => Key.PageUp,
        SDL_Keycode.SDLK_PAGEDOWN => Key.PageDown,
        SDL_Keycode.SDLK_LEFT => Key.Left,
        SDL_Keycode.SDLK_UP => Key.Up,
        SDL_Keycode.SDLK_RIGHT => Key.Right,
        SDL_Keycode.SDLK_DOWN => Key.Down,
        SDL_Keycode.SDLK_APPLICATION or SDL_Keycode.SDLK_MENU => Key.Menu,
        SDL_Keycode.SDLK_PLUS or SDL_Keycode.SDLK_KP_PLUS => Key.Plus,
        SDL_Keycode.SDLK_MINUS or SDL_Keycode.SDLK_KP_MINUS => Key.Minus,
        SDL_Keycode.SDLK_EQUALS or SDL_Keycode.SDLK_KP_EQUALS => Key.Equal,
        SDL_Keycode.SDLK_COMMA => Key.Comma,
        SDL_Keycode.SDLK_PERIOD => Key.Period,
        SDL_Keycode.SDLK_SLASH or SDL_Keycode.SDLK_KP_DIVIDE => Key.Slash,
        SDL_Keycode.SDLK_BACKSLASH => Key.Backslash,
        SDL_Keycode.SDLK_SEMICOLON => Key.Semicolon,
        SDL_Keycode.SDLK_APOSTROPHE => Key.Quote,
        SDL_Keycode.SDLK_GRAVE => Key.Backquote,
        SDL_Keycode.SDLK_LEFTBRACKET => Key.BracketLeft,
        SDL_Keycode.SDLK_RIGHTBRACKET => Key.BracketRight,
        _ => Key.None,
    };

    /// <summary>Gets a key by its place. A scancode is the place on the keyboard, for each layout.</summary>
    public static PhysicalKey GetPhysicalKey(SDL_Scancode code) => code switch
    {
        >= SDL_Scancode.SDL_SCANCODE_A and <= SDL_Scancode.SDL_SCANCODE_Z => PhysicalKey.A + (int)(code - SDL_Scancode.SDL_SCANCODE_A),
        >= SDL_Scancode.SDL_SCANCODE_1 and <= SDL_Scancode.SDL_SCANCODE_9 => PhysicalKey.D1 + (int)(code - SDL_Scancode.SDL_SCANCODE_1),
        SDL_Scancode.SDL_SCANCODE_0 => PhysicalKey.D0,
        >= SDL_Scancode.SDL_SCANCODE_F1 and <= SDL_Scancode.SDL_SCANCODE_F12 => PhysicalKey.F1 + (int)(code - SDL_Scancode.SDL_SCANCODE_F1),
        >= SDL_Scancode.SDL_SCANCODE_F13 and <= SDL_Scancode.SDL_SCANCODE_F24 => PhysicalKey.F13 + (int)(code - SDL_Scancode.SDL_SCANCODE_F13),
        >= SDL_Scancode.SDL_SCANCODE_KP_1 and <= SDL_Scancode.SDL_SCANCODE_KP_9 => PhysicalKey.NumPad1 + (int)(code - SDL_Scancode.SDL_SCANCODE_KP_1),
        SDL_Scancode.SDL_SCANCODE_KP_0 => PhysicalKey.NumPad0,
        SDL_Scancode.SDL_SCANCODE_KP_PLUS => PhysicalKey.NumPadAdd,
        SDL_Scancode.SDL_SCANCODE_KP_MINUS => PhysicalKey.NumPadSubtract,
        SDL_Scancode.SDL_SCANCODE_KP_MULTIPLY => PhysicalKey.NumPadMultiply,
        SDL_Scancode.SDL_SCANCODE_KP_DIVIDE => PhysicalKey.NumPadDivide,
        SDL_Scancode.SDL_SCANCODE_KP_PERIOD => PhysicalKey.NumPadDecimal,
        SDL_Scancode.SDL_SCANCODE_KP_EQUALS => PhysicalKey.NumPadEqual,
        SDL_Scancode.SDL_SCANCODE_KP_ENTER => PhysicalKey.NumPadEnter,
        SDL_Scancode.SDL_SCANCODE_RETURN => PhysicalKey.Enter,
        SDL_Scancode.SDL_SCANCODE_ESCAPE => PhysicalKey.Escape,
        SDL_Scancode.SDL_SCANCODE_BACKSPACE => PhysicalKey.Backspace,
        SDL_Scancode.SDL_SCANCODE_TAB => PhysicalKey.Tab,
        SDL_Scancode.SDL_SCANCODE_SPACE => PhysicalKey.Space,
        SDL_Scancode.SDL_SCANCODE_MINUS => PhysicalKey.Minus,
        SDL_Scancode.SDL_SCANCODE_EQUALS => PhysicalKey.Equal,
        SDL_Scancode.SDL_SCANCODE_LEFTBRACKET => PhysicalKey.BracketLeft,
        SDL_Scancode.SDL_SCANCODE_RIGHTBRACKET => PhysicalKey.BracketRight,

        // One key at the same place. Some keyboards of the ISO form send the second code.
        SDL_Scancode.SDL_SCANCODE_BACKSLASH or SDL_Scancode.SDL_SCANCODE_NONUSHASH => PhysicalKey.Backslash,
        SDL_Scancode.SDL_SCANCODE_SEMICOLON => PhysicalKey.Semicolon,
        SDL_Scancode.SDL_SCANCODE_APOSTROPHE => PhysicalKey.Quote,
        SDL_Scancode.SDL_SCANCODE_GRAVE => PhysicalKey.Backquote,
        SDL_Scancode.SDL_SCANCODE_COMMA => PhysicalKey.Comma,
        SDL_Scancode.SDL_SCANCODE_PERIOD => PhysicalKey.Period,
        SDL_Scancode.SDL_SCANCODE_SLASH => PhysicalKey.Slash,
        SDL_Scancode.SDL_SCANCODE_NONUSBACKSLASH => PhysicalKey.IntlBackslash,
        SDL_Scancode.SDL_SCANCODE_INTERNATIONAL1 => PhysicalKey.IntlRo,
        SDL_Scancode.SDL_SCANCODE_INTERNATIONAL2 => PhysicalKey.KanaMode,
        SDL_Scancode.SDL_SCANCODE_INTERNATIONAL3 => PhysicalKey.IntlYen,
        SDL_Scancode.SDL_SCANCODE_INTERNATIONAL4 => PhysicalKey.Convert,
        SDL_Scancode.SDL_SCANCODE_INTERNATIONAL5 => PhysicalKey.NonConvert,
        SDL_Scancode.SDL_SCANCODE_LANG1 => PhysicalKey.Lang1,
        SDL_Scancode.SDL_SCANCODE_LANG2 => PhysicalKey.Lang2,
        SDL_Scancode.SDL_SCANCODE_CAPSLOCK => PhysicalKey.CapsLock,
        SDL_Scancode.SDL_SCANCODE_NUMLOCKCLEAR => PhysicalKey.NumLock,
        SDL_Scancode.SDL_SCANCODE_SCROLLLOCK => PhysicalKey.ScrollLock,
        SDL_Scancode.SDL_SCANCODE_PRINTSCREEN => PhysicalKey.PrintScreen,
        SDL_Scancode.SDL_SCANCODE_PAUSE => PhysicalKey.Pause,
        SDL_Scancode.SDL_SCANCODE_INSERT => PhysicalKey.Insert,
        SDL_Scancode.SDL_SCANCODE_DELETE => PhysicalKey.Delete,
        SDL_Scancode.SDL_SCANCODE_HOME => PhysicalKey.Home,
        SDL_Scancode.SDL_SCANCODE_END => PhysicalKey.End,
        SDL_Scancode.SDL_SCANCODE_PAGEUP => PhysicalKey.PageUp,
        SDL_Scancode.SDL_SCANCODE_PAGEDOWN => PhysicalKey.PageDown,
        SDL_Scancode.SDL_SCANCODE_LEFT => PhysicalKey.Left,
        SDL_Scancode.SDL_SCANCODE_UP => PhysicalKey.Up,
        SDL_Scancode.SDL_SCANCODE_RIGHT => PhysicalKey.Right,
        SDL_Scancode.SDL_SCANCODE_DOWN => PhysicalKey.Down,
        SDL_Scancode.SDL_SCANCODE_LSHIFT => PhysicalKey.ShiftLeft,
        SDL_Scancode.SDL_SCANCODE_RSHIFT => PhysicalKey.ShiftRight,
        SDL_Scancode.SDL_SCANCODE_LCTRL => PhysicalKey.ControlLeft,
        SDL_Scancode.SDL_SCANCODE_RCTRL => PhysicalKey.ControlRight,
        SDL_Scancode.SDL_SCANCODE_LALT => PhysicalKey.AltLeft,
        SDL_Scancode.SDL_SCANCODE_RALT => PhysicalKey.AltRight,
        SDL_Scancode.SDL_SCANCODE_LGUI => PhysicalKey.SystemLeft,
        SDL_Scancode.SDL_SCANCODE_RGUI => PhysicalKey.SystemRight,
        SDL_Scancode.SDL_SCANCODE_APPLICATION or SDL_Scancode.SDL_SCANCODE_MENU => PhysicalKey.Menu,
        _ => PhysicalKey.None,
    };

    /// <summary>Gets the character that a key writes, as far as the layout alone says it, or 0. An accent that waits for its letter is not known here.</summary>
    /// <param name="e">The key.</param>
    /// <param name="isMacOS">On macOS, Option writes characters too, and the number pad always writes digits.</param>
    public static Rune GetCharacter(in SDL_KeyboardEvent e, bool isMacOS)
    {
        var modifiers = FindAltGr(e);
        if ((modifiers & SDL_Keymod.SDL_KMOD_MODE) != 0)
        {
            // Some systems tell the key itself too.
            modifiers &= ~SDL_Keymod.SDL_KMOD_RALT;
        }

        if ((modifiers & (SDL_Keymod.SDL_KMOD_CTRL | SDL_Keymod.SDL_KMOD_GUI | (isMacOS ? 0 : SDL_Keymod.SDL_KMOD_ALT))) != 0)
        {
            return default;
        }

        var key = SDL_GetKeyFromScancode(e.scancode, modifiers, false);
        return GetCharacter(key switch
        {
            >= SDL_Keycode.SDLK_KP_1 and <= SDL_Keycode.SDLK_KP_PERIOD when !isMacOS && (modifiers & (SDL_Keymod.SDL_KMOD_NUM | SDL_Keymod.SDL_KMOD_SHIFT)) != SDL_Keymod.SDL_KMOD_NUM => 0,
            >= SDL_Keycode.SDLK_KP_1 and <= SDL_Keycode.SDLK_KP_9 => '1' + (int)(key - SDL_Keycode.SDLK_KP_1),
            SDL_Keycode.SDLK_KP_0 => '0',
            SDL_Keycode.SDLK_KP_PERIOD => '.',
            SDL_Keycode.SDLK_KP_COMMA => ',',
            SDL_Keycode.SDLK_KP_PLUS => '+',
            SDL_Keycode.SDLK_KP_MINUS => '-',
            SDL_Keycode.SDLK_KP_MULTIPLY => '*',
            SDL_Keycode.SDLK_KP_DIVIDE => '/',
            SDL_Keycode.SDLK_KP_EQUALS => '=',
            _ => (int)key,
        });
    }

    // A key without a character has a number beyond Unicode, and one that writes several of them the replacement character.
    private static Rune GetCharacter(int code) => Rune.TryCreate(code, out var rune) && !Rune.IsControl(rune) && rune != Rune.ReplacementChar ? rune : default;

    /// <summary>Gets the modifiers of a key, with AltGr where it is one.</summary>
    public static SDL_Keymod FindAltGr(in SDL_KeyboardEvent e)
        => OperatingSystem.IsWindows() && (e.mod & SDL_Keymod.SDL_KMOD_RALT) != 0
            ? FindAltGr(e.mod, isWindows: true, HasAltGr(static (code, modifiers) => SDL_GetKeyFromScancode(code, modifiers, false)))
            : e.mod;

    /// <summary>Gets whether the right Alt is AltGr in a layout: some key writes something else with it, alone or with Shift.</summary>
    /// <param name="layout">Gets the key of a layout for a place on the keyboard and modifiers.</param>
    internal static bool HasAltGr(Func<SDL_Scancode, SDL_Keymod, SDL_Keycode> layout)
    {
        for (var code = SDL_Scancode.SDL_SCANCODE_A; code <= SDL_Scancode.SDL_SCANCODE_SLASH; code++)
        {
            if (Writes(code, SDL_Keymod.SDL_KMOD_NONE) || Writes(code, SDL_Keymod.SDL_KMOD_SHIFT))
            {
                return true;
            }
        }

        return false;

        // Several characters are the replacement character here, and they count too. Without an entry for AltGr, SDL gives the key without it.
        bool Writes(SDL_Scancode code, SDL_Keymod shift)
            => layout(code, SDL_Keymod.SDL_KMOD_MODE | shift) is var key && Rune.TryCreate((int)key, out var rune) && !Rune.IsControl(rune) && key != layout(code, shift);
    }

    /// <summary>
    /// Finds AltGr on Windows. The system sends the left Control before it, which SDL leaves out in most cases. What stays is the right Alt, and only the layout tells
    /// the two apart.
    /// </summary>
    /// <param name="modifiers">The modifiers of SDL.</param>
    /// <param name="isWindows">Whether this is Windows.</param>
    /// <param name="hasAltGr">Whether the right Alt is AltGr in the layout.</param>
    internal static SDL_Keymod FindAltGr(SDL_Keymod modifiers, bool isWindows, bool hasAltGr)
        => isWindows && hasAltGr && (modifiers & (SDL_Keymod.SDL_KMOD_ALT | SDL_Keymod.SDL_KMOD_RCTRL)) == SDL_Keymod.SDL_KMOD_RALT
            ? (modifiers & ~(SDL_Keymod.SDL_KMOD_RALT | SDL_Keymod.SDL_KMOD_LCTRL)) | SDL_Keymod.SDL_KMOD_MODE
            : modifiers;

    public static KeyModifiers GetModifiers(SDL_Keymod modifiers) => GetModifiers(modifiers, OperatingSystem.IsWindows());

    /// <param name="modifiers">The modifiers of SDL.</param>
    /// <param name="isWindows">Whether the left Control and the right Alt together are AltGr.</param>
    public static KeyModifiers GetModifiers(SDL_Keymod modifiers, bool isWindows)
    {
        const SDL_Keymod AltGrOfWindows = SDL_Keymod.SDL_KMOD_LCTRL | SDL_Keymod.SDL_KMOD_RALT;
        var altGr = KeyModifiers.None;
        if (isWindows && (modifiers & AltGrOfWindows) == AltGrOfWindows)
        {
            altGr = KeyModifiers.AltGr;
            modifiers &= ~AltGrOfWindows;
        }
        else if ((modifiers & SDL_Keymod.SDL_KMOD_MODE) != 0)
        {
            altGr = KeyModifiers.AltGr;
            modifiers &= ~SDL_Keymod.SDL_KMOD_RALT;
        }

        return altGr
            | ((modifiers & SDL_Keymod.SDL_KMOD_SHIFT) != 0 ? KeyModifiers.Shift : 0)
            | ((modifiers & SDL_Keymod.SDL_KMOD_CTRL) != 0 ? KeyModifiers.Control : 0)
            | ((modifiers & SDL_Keymod.SDL_KMOD_ALT) != 0 ? KeyModifiers.Alt : 0)
            | ((modifiers & SDL_Keymod.SDL_KMOD_GUI) != 0 ? KeyModifiers.System : 0);
    }

    public static KeyLocks GetLocks(SDL_Keymod modifiers)
        => ((modifiers & SDL_Keymod.SDL_KMOD_CAPS) != 0 ? KeyLocks.Caps : 0)
            | ((modifiers & SDL_Keymod.SDL_KMOD_NUM) != 0 ? KeyLocks.Num : 0)
            | ((modifiers & SDL_Keymod.SDL_KMOD_SCROLL) != 0 ? KeyLocks.Scroll : 0);

    private static Key GetNumberPadKey(SDL_Keycode key, bool hasDigits) => key switch
    {
        SDL_Keycode.SDLK_KP_0 => hasDigits ? Key.D0 : Key.Insert,
        SDL_Keycode.SDLK_KP_1 => hasDigits ? Key.D1 : Key.End,
        SDL_Keycode.SDLK_KP_2 => hasDigits ? Key.D2 : Key.Down,
        SDL_Keycode.SDLK_KP_3 => hasDigits ? Key.D3 : Key.PageDown,
        SDL_Keycode.SDLK_KP_4 => hasDigits ? Key.D4 : Key.Left,
        SDL_Keycode.SDLK_KP_5 => hasDigits ? Key.D5 : Key.None,
        SDL_Keycode.SDLK_KP_6 => hasDigits ? Key.D6 : Key.Right,
        SDL_Keycode.SDLK_KP_7 => hasDigits ? Key.D7 : Key.Home,
        SDL_Keycode.SDLK_KP_8 => hasDigits ? Key.D8 : Key.Up,
        SDL_Keycode.SDLK_KP_9 => hasDigits ? Key.D9 : Key.PageUp,
        _ => hasDigits ? Key.Period : Key.Delete,
    };
}
