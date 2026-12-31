// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;

namespace Editor.Model;

/// <summary>How the lines of a file are indented.</summary>
/// <param name="Size">How wide an indent is.</param>
/// <param name="HasTabs">Whether it is a tab.</param>
public readonly record struct Indent(int Size, bool HasTabs)
{
    // The start of a file says it, and a large one is not read for this.
    private const int MostLines = 2_000;

    /// <summary>Gets the words for the user.</summary>
    public string Text => HasTabs ? "Tabs" : $"{Size} spaces";

    /// <summary>Finds out what the lines of a text have.</summary>
    /// <param name="text">The text.</param>
    /// <param name="usual">What is taken when they do not show it.</param>
    public static Indent Find(TextSnapshot text, Indent usual)
    {
        Span<char> start = stackalloc char[64];
        Span<int> steps = stackalloc int[9];
        steps.Clear();
        var (tabs, spaces, last) = (0, 0, 0);
        for (var i = 0; i < Math.Min(MostLines, text.LineCount); i++)
        {
            var line = text.GetLine(i);
            var head = start[..Math.Min(start.Length, line.Length)];
            text.CopyTo(line.Start, head);
            if (head is ['\t', ..])
            {
                tabs++;
                continue;
            }

            var width = head.IndexOfAnyExcept(' ');
            if (width < 0 || head[width] == '*')
            {
                // An empty line says nothing, and a comment with a star at each line is one space further.
                continue;
            }

            spaces += width > 0 ? 1 : 0;
            if (width > last && width - last < steps.Length)
            {
                steps[width - last]++;
            }

            last = width;
        }

        if (tabs > spaces)
        {
            return usual with { HasTabs = true };
        }

        var best = 0;
        for (var size = 2; size < steps.Length; size++)
        {
            best = steps[size] > steps[best] ? size : best;
        }

        return spaces == 0 || best == 0 ? usual : new Indent(best, HasTabs: false);
    }
}
