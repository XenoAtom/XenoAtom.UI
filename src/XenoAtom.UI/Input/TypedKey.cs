// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>The keys with which a program writes a text, for tests and agents.</summary>
internal static class TypedKey
{
    /// <summary>Gets the key and its modifiers for a character, or no key when the character comes alone, as from an input method.</summary>
    public static (Key Key, KeyModifiers Modifiers) Find(string character) => character is not [var c]
        ? (Key.None, KeyModifiers.None)
        : c switch
        {
            >= 'a' and <= 'z' => (Key.A + (c - 'a'), KeyModifiers.None),
            >= 'A' and <= 'Z' => (Key.A + (c - 'A'), KeyModifiers.Shift),
            >= '0' and <= '9' => (Key.D0 + (c - '0'), KeyModifiers.None),
            ' ' => (Key.Space, KeyModifiers.None),
            _ => (Key.None, KeyModifiers.None),
        };
}
