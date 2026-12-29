// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SDL3;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>The keys of SDL.</summary>
internal static class SdlKeys
{
    public static Key GetKey(SDL.Keycode key) => key switch
    {
        >= SDL.Keycode.A and <= SDL.Keycode.Z => Key.A + (int)(key - SDL.Keycode.A),
        >= SDL.Keycode.Alpha0 and <= SDL.Keycode.Alpha9 => Key.D0 + (int)(key - SDL.Keycode.Alpha0),
        >= SDL.Keycode.F1 and <= SDL.Keycode.F12 => Key.F1 + (int)(key - SDL.Keycode.F1),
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
        _ => Key.None,
    };

    public static KeyModifiers GetModifiers(SDL.Keymod modifiers)
        => ((modifiers & SDL.Keymod.Shift) != 0 ? KeyModifiers.Shift : 0)
            | ((modifiers & SDL.Keymod.Ctrl) != 0 ? KeyModifiers.Control : 0)
            | ((modifiers & SDL.Keymod.Alt) != 0 ? KeyModifiers.Alt : 0)
            | ((modifiers & SDL.Keymod.GUI) != 0 ? KeyModifiers.System : 0);
}
