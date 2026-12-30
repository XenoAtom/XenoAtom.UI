// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A control whose fields can get a text of the clipboard that is meant for all of it.</summary>
internal interface IPasteTarget
{
    /// <summary>Takes a text that somebody has pasted into a field.</summary>
    /// <param name="field">The field.</param>
    /// <param name="text">The text.</param>
    /// <param name="isOfProgram">Whether a program has pasted it.</param>
    /// <returns>Whether it was taken. Otherwise it goes to the caret of the field.</returns>
    bool TakePasted(TextField field, string text, bool isOfProgram);
}
