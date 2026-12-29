// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>A key by its place on the keyboard. The names are those of the keys at the same place of an American keyboard.</summary>
public enum PhysicalKey
{
    /// <summary>No key, or one that has no name here.</summary>
    None,

    /// <summary>The place of A.</summary>
    A,

    /// <summary>The place of B.</summary>
    B,

    /// <summary>The place of C.</summary>
    C,

    /// <summary>The place of D.</summary>
    D,

    /// <summary>The place of E.</summary>
    E,

    /// <summary>The place of F.</summary>
    F,

    /// <summary>The place of G.</summary>
    G,

    /// <summary>The place of H.</summary>
    H,

    /// <summary>The place of I.</summary>
    I,

    /// <summary>The place of J.</summary>
    J,

    /// <summary>The place of K.</summary>
    K,

    /// <summary>The place of L.</summary>
    L,

    /// <summary>The place of M.</summary>
    M,

    /// <summary>The place of N.</summary>
    N,

    /// <summary>The place of O.</summary>
    O,

    /// <summary>The place of P.</summary>
    P,

    /// <summary>The place of Q.</summary>
    Q,

    /// <summary>The place of R.</summary>
    R,

    /// <summary>The place of S.</summary>
    S,

    /// <summary>The place of T.</summary>
    T,

    /// <summary>The place of U.</summary>
    U,

    /// <summary>The place of V.</summary>
    V,

    /// <summary>The place of W.</summary>
    W,

    /// <summary>The place of X.</summary>
    X,

    /// <summary>The place of Y.</summary>
    Y,

    /// <summary>The place of Z.</summary>
    Z,

    /// <summary>The place of 0 above the letters.</summary>
    D0,

    /// <summary>The place of 1 above the letters.</summary>
    D1,

    /// <summary>The place of 2 above the letters.</summary>
    D2,

    /// <summary>The place of 3 above the letters.</summary>
    D3,

    /// <summary>The place of 4 above the letters.</summary>
    D4,

    /// <summary>The place of 5 above the letters.</summary>
    D5,

    /// <summary>The place of 6 above the letters.</summary>
    D6,

    /// <summary>The place of 7 above the letters.</summary>
    D7,

    /// <summary>The place of 8 above the letters.</summary>
    D8,

    /// <summary>The place of 9 above the letters.</summary>
    D9,

    /// <summary>F1.</summary>
    F1,

    /// <summary>F2.</summary>
    F2,

    /// <summary>F3.</summary>
    F3,

    /// <summary>F4.</summary>
    F4,

    /// <summary>F5.</summary>
    F5,

    /// <summary>F6.</summary>
    F6,

    /// <summary>F7.</summary>
    F7,

    /// <summary>F8.</summary>
    F8,

    /// <summary>F9.</summary>
    F9,

    /// <summary>F10.</summary>
    F10,

    /// <summary>F11.</summary>
    F11,

    /// <summary>F12.</summary>
    F12,

    /// <summary>F13.</summary>
    F13,

    /// <summary>F14.</summary>
    F14,

    /// <summary>F15.</summary>
    F15,

    /// <summary>F16.</summary>
    F16,

    /// <summary>F17.</summary>
    F17,

    /// <summary>F18.</summary>
    F18,

    /// <summary>F19.</summary>
    F19,

    /// <summary>F20.</summary>
    F20,

    /// <summary>F21.</summary>
    F21,

    /// <summary>F22.</summary>
    F22,

    /// <summary>F23.</summary>
    F23,

    /// <summary>F24.</summary>
    F24,

    /// <summary>Enter.</summary>
    Enter,

    /// <summary>Escape.</summary>
    Escape,

    /// <summary>Backspace.</summary>
    Backspace,

    /// <summary>Tab.</summary>
    Tab,

    /// <summary>The space bar.</summary>
    Space,

    /// <summary>The place of the minus sign, at the right of 0.</summary>
    Minus,

    /// <summary>The place of the equal sign.</summary>
    Equal,

    /// <summary>The place of [, at the right of P.</summary>
    BracketLeft,

    /// <summary>The place of ].</summary>
    BracketRight,

    /// <summary>The place of the backslash, above Enter or at the left of it.</summary>
    Backslash,

    /// <summary>The place of the semicolon, at the right of L.</summary>
    Semicolon,

    /// <summary>The place of the apostrophe.</summary>
    Quote,

    /// <summary>The key at the left of 1.</summary>
    Backquote,

    /// <summary>The place of the comma, at the right of M.</summary>
    Comma,

    /// <summary>The place of the period.</summary>
    Period,

    /// <summary>The place of the slash.</summary>
    Slash,

    /// <summary>The key between the left Shift and Z, which not all keyboards have.</summary>
    IntlBackslash,

    /// <summary>The key at the left of the right Shift on a Japanese keyboard.</summary>
    IntlRo,

    /// <summary>The key at the left of Backspace on a Japanese keyboard.</summary>
    IntlYen,

    /// <summary>Henkan on a Japanese keyboard.</summary>
    Convert,

    /// <summary>Muhenkan on a Japanese keyboard.</summary>
    NonConvert,

    /// <summary>Katakana and Hiragana on a Japanese keyboard.</summary>
    KanaMode,

    /// <summary>Han/Yeong on a Korean keyboard, Kana on the Japanese one of a Mac.</summary>
    Lang1,

    /// <summary>Hanja on a Korean keyboard, Eisu on the Japanese one of a Mac.</summary>
    Lang2,

    /// <summary>Caps Lock.</summary>
    CapsLock,

    /// <summary>Num Lock.</summary>
    NumLock,

    /// <summary>Scroll Lock.</summary>
    ScrollLock,

    /// <summary>Print Screen.</summary>
    PrintScreen,

    /// <summary>Pause.</summary>
    Pause,

    /// <summary>Insert.</summary>
    Insert,

    /// <summary>Delete.</summary>
    Delete,

    /// <summary>Home.</summary>
    Home,

    /// <summary>End.</summary>
    End,

    /// <summary>Page up.</summary>
    PageUp,

    /// <summary>Page down.</summary>
    PageDown,

    /// <summary>The left arrow.</summary>
    Left,

    /// <summary>The up arrow.</summary>
    Up,

    /// <summary>The right arrow.</summary>
    Right,

    /// <summary>The down arrow.</summary>
    Down,

    /// <summary>The left Shift.</summary>
    ShiftLeft,

    /// <summary>The right Shift.</summary>
    ShiftRight,

    /// <summary>The left Control.</summary>
    ControlLeft,

    /// <summary>The right Control.</summary>
    ControlRight,

    /// <summary>The left Alt.</summary>
    AltLeft,

    /// <summary>The right Alt, or AltGr.</summary>
    AltRight,

    /// <summary>The left key of the system.</summary>
    SystemLeft,

    /// <summary>The right key of the system.</summary>
    SystemRight,

    /// <summary>The key that opens a menu.</summary>
    Menu,

    /// <summary>0 of the number pad.</summary>
    NumPad0,

    /// <summary>1 of the number pad.</summary>
    NumPad1,

    /// <summary>2 of the number pad.</summary>
    NumPad2,

    /// <summary>3 of the number pad.</summary>
    NumPad3,

    /// <summary>4 of the number pad.</summary>
    NumPad4,

    /// <summary>5 of the number pad.</summary>
    NumPad5,

    /// <summary>6 of the number pad.</summary>
    NumPad6,

    /// <summary>7 of the number pad.</summary>
    NumPad7,

    /// <summary>8 of the number pad.</summary>
    NumPad8,

    /// <summary>9 of the number pad.</summary>
    NumPad9,

    /// <summary>+ of the number pad.</summary>
    NumPadAdd,

    /// <summary>- of the number pad.</summary>
    NumPadSubtract,

    /// <summary>* of the number pad.</summary>
    NumPadMultiply,

    /// <summary>/ of the number pad.</summary>
    NumPadDivide,

    /// <summary>The decimal sign of the number pad.</summary>
    NumPadDecimal,

    /// <summary>= of the number pad.</summary>
    NumPadEqual,

    /// <summary>Enter of the number pad.</summary>
    NumPadEnter,
}
