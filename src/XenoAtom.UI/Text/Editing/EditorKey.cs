// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Text;

/// <summary>What a key does in a text: it moves the caret, or deletes up to where the caret would go.</summary>
internal readonly record struct EditorKey(CaretMove Move, bool Extends, bool Deletes)
{
    /// <summary>Finds what a key does on a system. What needs the clipboard or undo is a <see cref="Command"/>, because a menu shows it too.</summary>
    /// <param name="e">The key.</param>
    /// <param name="style">The system.</param>
    /// <param name="isMultiline">Whether the text has several lines. Otherwise up and down belong to what is around the field, except on a Mac.</param>
    public static EditorKey? Find(in KeyEvent e, KeyboardStyle style, bool isMultiline)
    {
        var isMac = style == KeyboardStyle.Mac;
        var extends = (e.Modifiers & KeyModifiers.Shift) != 0;
        var modifiers = e.Modifiers & ~KeyModifiers.Shift;
        if (modifiers == KeyModifiers.Control && isMac)
        {
            // The keys of Emacs, which work in each field of a Mac.
            return e.Key switch
            {
                Key.A => Go(CaretMove.LineStart),
                Key.E => Go(CaretMove.LineEnd),
                Key.B => Go(CaretMove.Left),
                Key.F => Go(CaretMove.Right),
                Key.P when isMultiline => Go(CaretMove.Up),
                Key.N when isMultiline => Go(CaretMove.Down),
                Key.H => Delete(CaretMove.Left),
                Key.D => Delete(CaretMove.Right),
                Key.K => Delete(CaretMove.LineEnd),
                _ => null,
            };
        }

        var byWord = modifiers == (isMac ? KeyModifiers.Alt : KeyModifiers.Control);
        var byLine = isMac && modifiers == KeyModifiers.System;
        if (modifiers != KeyModifiers.None && !byWord && !byLine)
        {
            return null;
        }

        return e.Key switch
        {
            Key.Left => Go(byWord ? CaretMove.WordLeft : byLine ? CaretMove.LineStart : CaretMove.Left),
            Key.Right => Go(byWord ? CaretMove.WordRight : byLine ? CaretMove.LineEnd : CaretMove.Right),
            Key.Home => Go(byWord && !isMac ? CaretMove.TextStart : CaretMove.LineStart),
            Key.End => Go(byWord && !isMac ? CaretMove.TextEnd : CaretMove.LineEnd),
            Key.Up when byLine => Go(CaretMove.TextStart),
            Key.Down when byLine => Go(CaretMove.TextEnd),
            Key.Up when !byWord && (isMultiline || isMac) => Go(CaretMove.Up),
            Key.Down when !byWord && (isMultiline || isMac) => Go(CaretMove.Down),
            Key.PageUp when isMultiline && modifiers == KeyModifiers.None => Go(CaretMove.PageUp),
            Key.PageDown when isMultiline && modifiers == KeyModifiers.None => Go(CaretMove.PageDown),
            Key.Backspace => Delete(byWord ? CaretMove.WordLeft : byLine ? CaretMove.LineStart : CaretMove.Left),

            // Shift+Delete cuts on Windows and Linux.
            Key.Delete when isMac || !extends => Delete(byWord ? CaretMove.WordRight : byLine ? CaretMove.LineEnd : CaretMove.Right),
            _ => null,
        };

        EditorKey Go(CaretMove move) => new(move, extends, Deletes: false);

        static EditorKey Delete(CaretMove move) => new(move, Extends: false, Deletes: true);
    }
}
