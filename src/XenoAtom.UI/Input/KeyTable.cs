// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>What a key has done to the commands of one visual.</summary>
internal enum KeyUse
{
    /// <summary>Nothing. None of them has it.</summary>
    None,

    /// <summary>The command has run.</summary>
    Run,

    /// <summary>It begins a sequence.</summary>
    Begin,

    /// <summary>It belongs to a command that is off.</summary>
    Off,
}

/// <summary>Knows commands by their keys.</summary>
/// <remarks>Only <see cref="CommandCollection"/> does. The input goes through this interface, so a native application without commands has none of their code.</remarks>
internal interface IKeyTable
{
    /// <summary>Uses a key.</summary>
    /// <param name="first">The first key of a sequence when this is the second one, or <see langword="null"/>.</param>
    /// <param name="pressed">The key.</param>
    /// <param name="press">Where and how it was pressed.</param>
    /// <returns>What it has done.</returns>
    KeyUse Press(KeyGesture? first, KeyGesture pressed, in KeyPress press);

    /// <summary>Gets whether a command begins with a key. A control leaves it to the command then.</summary>
    /// <param name="pressed">The key.</param>
    /// <param name="style">The style of the keyboard.</param>
    /// <returns>Whether one does, also when it is off.</returns>
    bool Has(KeyGesture pressed, KeyboardStyle style);
}

/// <summary>Where and how a key was pressed.</summary>
/// <param name="Source">The visual with the keyboard.</param>
/// <param name="Style">The style of the keyboard.</param>
/// <param name="IsForText">Whether the user types a text, so a key that writes a character is no shortcut.</param>
/// <param name="IsRepeat">Whether the key is held down, and this is not the first event.</param>
/// <param name="IsFromProgram">Whether a program has pressed it.</param>
internal readonly record struct KeyPress(Visual Source, KeyboardStyle Style, bool IsForText, bool IsRepeat, bool IsFromProgram);
