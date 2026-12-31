// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Text;

/// <summary>
/// Folds the lines that are indented more than the one before them. It works for most languages. A line that has only an opening bracket belongs to the one above it, and a closing bracket goes
/// with what it closes.
/// </summary>
public sealed class IndentFoldFinder : ITextFoldFinder
{
    // A tab goes to the next multiple of this. It only matters where a text has tabs and spaces.
    private const int TabSize = 4;

    /// <summary>Gets the finder.</summary>
    public static IndentFoldFinder Default { get; } = new();

    /// <inheritdoc/>
    public bool IsQuick => true;

    /// <inheritdoc/>
    public void FindFolds(TextSnapshot text, List<TextFold> folds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(folds);

        // The parts that have not ended yet, each with the line above it and the indent of that line.
        var open = new Stack<(int Line, int Indent)>();
        var (last, before) = (Line.None, Line.None);

        // A part that ends with the last line, when that one does not begin the next part.
        TextFold? closing = null;
        using var lines = text.ReadLines(0);
        for (var index = 0; lines.MoveNext(); index++)
        {
            if (index % 1024 == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var line = Line.Read(lines.Text, index);
            if (line.IsEmpty)
            {
                continue;
            }

            var opens = last.Index >= 0 && line.Indent > last.Indent;
            if (closing is { } fold)
            {
                // Such as "} else {": it stays, because what comes next is folded below it.
                folds.Add(opens ? fold with { LastLineIndex = before.Index } : fold);
                closing = null;
            }

            if (opens)
            {
                open.Push((last.Header, last.Indent));
            }

            while (open.TryPeek(out var top) && line.Indent <= top.Indent)
            {
                open.Pop();
                if (line.Indent == top.Indent && line.IsClosing)
                {
                    closing = new TextFold(top.Line, index);
                }
                else if (line.Indent == top.Indent && line.IsOnlyOpening)
                {
                    // The lines between a name and its bracket, such as the parameters of a method, belong to the same part.
                    line = line with { Header = top.Line };
                }
                else
                {
                    folds.Add(new TextFold(top.Line, last.Index));
                }
            }

            if (line.IsOnlyOpening && line.Header == index && last.Index >= 0 && last.Indent == line.Indent && last is { IsClosing: false, IsOnlyOpening: false })
            {
                line = line with { Header = last.Index };
            }

            (before, last) = (last, line);
        }

        if (closing is { } end)
        {
            folds.Add(end);
        }

        while (open.TryPop(out var rest))
        {
            folds.Add(new TextFold(rest.Line, last.Index));
        }
    }

    /// <summary>What is known about a line.</summary>
    /// <param name="Index">Its index.</param>
    /// <param name="Indent">Where its text begins.</param>
    /// <param name="Header">The line that stays when the lines below this one are folded.</param>
    /// <param name="IsOnlyOpening">Whether it has only an opening bracket.</param>
    /// <param name="IsClosing">Whether it begins with a closing bracket.</param>
    private readonly record struct Line(int Index, int Indent, int Header, bool IsOnlyOpening, bool IsClosing)
    {
        public static Line None => new(-1, -1, -1, false, false);

        public bool IsEmpty => Indent < 0;

        public static Line Read(ReadOnlySpan<char> text, int index)
        {
            var (indent, start) = (0, 0);
            for (; start < text.Length && text[start] is ' ' or '\t'; start++)
            {
                indent = text[start] == ' ' ? indent + 1 : ((indent / TabSize) + 1) * TabSize;
            }

            text = text[start..].TrimEnd();
            return text.IsEmpty ? new Line(index, -1, index, false, false) : new Line(index, indent, index, text is "{" or "(" or "[", text[0] is '}' or ')' or ']');
        }
    }
}
