// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>The words of the commands for a text.</summary>
internal static class EditWords
{
    public static WordAccessor Undo { get; } = new(static strings => strings.Undo);

    public static WordAccessor Redo { get; } = new(static strings => strings.Redo);

    public static WordAccessor Cut { get; } = new(static strings => strings.Cut);

    public static WordAccessor Copy { get; } = new(static strings => strings.Copy);

    public static WordAccessor Paste { get; } = new(static strings => strings.Paste);

    public static WordAccessor SelectAll { get; } = new(static strings => strings.SelectAll);
}
