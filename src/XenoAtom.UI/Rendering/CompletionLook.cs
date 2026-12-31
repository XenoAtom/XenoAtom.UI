// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The picture of each <see cref="TextCompletionKind"/> in Timbre. A kind that has a color in code has the same one here.</summary>
internal static class CompletionLook
{
    public static IconData? GetIcon(TextCompletionKind kind) => kind switch
    {
        TextCompletionKind.Keyword => Icons.Code,
        TextCompletionKind.Type => Icons.Network,
        TextCompletionKind.Method => Icons.Box,
        TextCompletionKind.Property => Icons.Tool,
        TextCompletionKind.Variable => Icons.Tag,
        _ => null,
    };

    public static ThemeColor GetColor(TextCompletionKind kind) => kind switch
    {
        TextCompletionKind.Keyword => ThemeColor.AccentInk,
        TextCompletionKind.Type => ThemeColor.CodeType,
        TextCompletionKind.Method => ThemeColor.CodeName,
        TextCompletionKind.Property => ThemeColor.CautionInk,
        _ => ThemeColor.InkFaint,
    };
}
