// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>A key of the keyboard, by what is printed on it in the layout of the user.</summary>
public enum Key
{
    /// <summary>No key, or one that has no name here.</summary>
    None,

    /// <summary>Enter, also the one of the number pad.</summary>
    Enter,

    /// <summary>Escape.</summary>
    Escape,

    /// <summary>The space bar.</summary>
    Space,

    /// <summary>Tab.</summary>
    Tab,

    /// <summary>Backspace.</summary>
    Backspace,

    /// <summary>Delete.</summary>
    Delete,

    /// <summary>Insert.</summary>
    Insert,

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

    /// <summary>The letter A.</summary>
    A,

    /// <summary>The letter B.</summary>
    B,

    /// <summary>The letter C.</summary>
    C,

    /// <summary>The letter D.</summary>
    D,

    /// <summary>The letter E.</summary>
    E,

    /// <summary>The letter F.</summary>
    F,

    /// <summary>The letter G.</summary>
    G,

    /// <summary>The letter H.</summary>
    H,

    /// <summary>The letter I.</summary>
    I,

    /// <summary>The letter J.</summary>
    J,

    /// <summary>The letter K.</summary>
    K,

    /// <summary>The letter L.</summary>
    L,

    /// <summary>The letter M.</summary>
    M,

    /// <summary>The letter N.</summary>
    N,

    /// <summary>The letter O.</summary>
    O,

    /// <summary>The letter P.</summary>
    P,

    /// <summary>The letter Q.</summary>
    Q,

    /// <summary>The letter R.</summary>
    R,

    /// <summary>The letter S.</summary>
    S,

    /// <summary>The letter T.</summary>
    T,

    /// <summary>The letter U.</summary>
    U,

    /// <summary>The letter V.</summary>
    V,

    /// <summary>The letter W.</summary>
    W,

    /// <summary>The letter X.</summary>
    X,

    /// <summary>The letter Y.</summary>
    Y,

    /// <summary>The letter Z.</summary>
    Z,

    /// <summary>The digit 0.</summary>
    D0,

    /// <summary>The digit 1.</summary>
    D1,

    /// <summary>The digit 2.</summary>
    D2,

    /// <summary>The digit 3.</summary>
    D3,

    /// <summary>The digit 4.</summary>
    D4,

    /// <summary>The digit 5.</summary>
    D5,

    /// <summary>The digit 6.</summary>
    D6,

    /// <summary>The digit 7.</summary>
    D7,

    /// <summary>The digit 8.</summary>
    D8,

    /// <summary>The digit 9.</summary>
    D9,

    /// <summary>The function key F1.</summary>
    F1,

    /// <summary>The function key F2.</summary>
    F2,

    /// <summary>The function key F3.</summary>
    F3,

    /// <summary>The function key F4.</summary>
    F4,

    /// <summary>The function key F5.</summary>
    F5,

    /// <summary>The function key F6.</summary>
    F6,

    /// <summary>The function key F7.</summary>
    F7,

    /// <summary>The function key F8.</summary>
    F8,

    /// <summary>The function key F9.</summary>
    F9,

    /// <summary>The function key F10.</summary>
    F10,

    /// <summary>The function key F11.</summary>
    F11,

    /// <summary>The function key F12.</summary>
    F12,

    /// <summary>The key that opens a menu.</summary>
    Menu,

    /// <summary>The function key F13.</summary>
    F13,

    /// <summary>The function key F14.</summary>
    F14,

    /// <summary>The function key F15.</summary>
    F15,

    /// <summary>The function key F16.</summary>
    F16,

    /// <summary>The function key F17.</summary>
    F17,

    /// <summary>The function key F18.</summary>
    F18,

    /// <summary>The function key F19.</summary>
    F19,

    /// <summary>The function key F20.</summary>
    F20,

    /// <summary>The function key F21.</summary>
    F21,

    /// <summary>The function key F22.</summary>
    F22,

    /// <summary>The function key F23.</summary>
    F23,

    /// <summary>The function key F24.</summary>
    F24,

    /// <summary>The character +. Where it needs Shift, the key is the one without it, such as <see cref="Equal"/> on a keyboard of the USA.</summary>
    Plus,

    /// <summary>The character -.</summary>
    Minus,

    /// <summary>The character =.</summary>
    Equal,

    /// <summary>The comma.</summary>
    Comma,

    /// <summary>The period.</summary>
    Period,

    /// <summary>The character /.</summary>
    Slash,

    /// <summary>The character \.</summary>
    Backslash,

    /// <summary>The semicolon.</summary>
    Semicolon,

    /// <summary>The character '.</summary>
    Quote,

    /// <summary>The character `.</summary>
    Backquote,

    /// <summary>The character [.</summary>
    BracketLeft,

    /// <summary>The character ].</summary>
    BracketRight,
}
