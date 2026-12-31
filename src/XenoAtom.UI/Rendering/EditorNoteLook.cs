// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The icon and the color of each <see cref="EditorNoteKind"/> in Timbre. They are the same before the line, below the text and in a hint.</summary>
internal static class EditorNoteLook
{
    public static IconData GetIcon(EditorNoteKind kind) => kind switch
    {
        EditorNoteKind.Error => Icons.Error,
        EditorNoteKind.Warning => Icons.Warning,
        EditorNoteKind.Bookmark => Icons.Bookmark,
        EditorNoteKind.Current => Icons.Play,
        _ => Icons.Info,
    };

    public static ThemeColor GetColor(EditorNoteKind kind) => kind switch
    {
        EditorNoteKind.Error or EditorNoteKind.Removed => ThemeColor.Fault,
        EditorNoteKind.Warning => ThemeColor.Caution,
        EditorNoteKind.Added => ThemeColor.Ok,
        EditorNoteKind.Current => ThemeColor.Signal,
        _ => ThemeColor.Accent,
    };
}
