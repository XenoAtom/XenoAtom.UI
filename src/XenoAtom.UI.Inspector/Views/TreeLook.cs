// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>How a node and its numbers look everywhere in the window.</summary>
internal static class TreeLook
{
    private const int LongestText = 80;

    /// <summary>Gets what a node says, in one line, or <see langword="null"/>.</summary>
    public static string? GetText(NodeInfo node)
    {
        if ((node.Name is { Length: > 0 } ? node.Name : node.Value) is not { Length: > 0 } text)
        {
            return null;
        }

        var end = text.AsSpan().IndexOfAny('\r', '\n');
        var line = end < 0 ? text : text[..end];
        return VisibleText.Of(line.Length > LongestText || end >= 0 ? $"{line.AsSpan(0, Math.Min(line.Length, LongestText))}…" : line);
    }

    /// <summary>Gets a name by which a person finds a node.</summary>
    public static string GetName(NodeInfo node) => string.Join(' ', new[] { node.Type, node.Id is { } id ? $"#{VisibleText.Of(id)}" : null, GetText(node) }.Where(static part => part is not null));

    public static string GetNumber(double value) => double.IsFinite(value) ? value.ToString("0.##", CultureInfo.CurrentCulture) : "Not set";

    public static string GetSize(double width, double height) => $"{GetNumber(width)} × {GetNumber(height)}";

    public static string GetPlace(Box box) => $"{GetSize(box.Width, box.Height)} at {GetNumber(box.X)}, {GetNumber(box.Y)}";
}
