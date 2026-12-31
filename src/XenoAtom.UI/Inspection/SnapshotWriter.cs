// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.UI.Accessibility;

namespace XenoAtom.UI.Inspection;

/// <summary>Writes nodes as text, the same on each computer.</summary>
internal static class SnapshotWriter
{
    public static string Write(UISnapshot snapshot, bool includeNumbers)
    {
        var text = new StringBuilder();
        var around = new Stack<(int Number, bool IsCut)>();
        foreach (ref readonly var node in snapshot.Nodes.AsSpan())
        {
            LeaveUntil(node.Parent);
            StartLine(text, around.Count);
            Write(text, node, snapshot.Tree, includeNumbers);
            around.Push((node.Number, node.IsCut));
        }

        LeaveUntil(0);
        if (snapshot.OmittedVisuals > 0)
        {
            StartLine(text, 0);
            text.Append(CultureInfo.InvariantCulture, $"… {snapshot.OmittedVisuals} more visuals");
        }

        return text.ToString();

        // What is left out of a node comes after what is there.
        void LeaveUntil(int parent)
        {
            while (around.TryPeek(out var node) && node.Number != parent)
            {
                around.Pop();
                if (node.IsCut)
                {
                    StartLine(text, around.Count + 1);
                    text.Append('…');
                }
            }
        }
    }

    public static string Write(in UINode node)
    {
        var text = new StringBuilder();
        Write(text, node, node.Role == Role.None ? SnapshotTree.Visual : SnapshotTree.Semantic, includeNumbers: true);
        return text.ToString();
    }

    private static void StartLine(StringBuilder text, int depth)
    {
        if (text.Length > 0)
        {
            text.Append('\n');
        }

        text.Append(' ', depth * 2);
    }

    private static void Write(StringBuilder text, in UINode node, SnapshotTree tree, bool includeNumbers)
    {
        if (tree == SnapshotTree.Visual)
        {
            text.Append(node.Type);
        }
        else
        {
            text.Append(node.Role);
        }

        if (node.Name is { } name)
        {
            text.Append(' ');
            Quote(text, name);
        }

        if (node.Id is { } id)
        {
            text.Append(" #");
            if (IsPlain(id))
            {
                text.Append(id);
            }
            else
            {
                Quote(text, id);
            }
        }

        if (includeNumbers)
        {
            text.Append(CultureInfo.InvariantCulture, $" [{node.Target}]");
        }

        if (node.Toggle != SemanticToggle.None)
        {
            text.Append(node.Toggle switch { SemanticToggle.On => " = on", SemanticToggle.Off => " = off", _ => " = mixed" });
        }

        if (node.Value is { } value)
        {
            text.Append(" = ");
            Quote(text, value);
        }

        if (node.ValuePart is { } part)
        {
            text.Append(CultureInfo.InvariantCulture, $", from character {part.Start + 1L} of {part.TextLength}");
        }

        if (node.Range is { } range)
        {
            text.Append(CultureInfo.InvariantCulture, $" = {range.Value} in {range.Minimum}..{range.Maximum}");
        }

        if (node.Position is { } position)
        {
            text.Append(CultureInfo.InvariantCulture, $", {position.Index + 1L} of {position.Count}");
        }

        if (node.Level is { } level)
        {
            // As a person counts and a screen reader says it.
            text.Append(CultureInfo.InvariantCulture, $", level {level + 1L}");
        }

        if (node.ItemCount is { } count)
        {
            text.Append(CultureInfo.InvariantCulture, $", {count} items");
        }

        if (node.States != SemanticStates.None)
        {
            text.Append(" (").Append(node.States).Append(')');
        }

        if (node.Error is { } error)
        {
            text.Append(" error ");
            Quote(text, error);
        }

        if (node.Help is { } help)
        {
            text.Append(" help ");
            Quote(text, help);
        }
    }

    private static bool IsPlain(string id)
    {
        foreach (var character in id)
        {
            if (!char.IsLetterOrDigit(character) && character is not ('-' or '_' or '.' or ':'))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Writes a text so that it stays in its line, and nobody takes a part of it for something else.</summary>
    private static void Quote(StringBuilder text, string value)
    {
        text.Append('"');
        foreach (var character in value)
        {
            switch (character)
            {
                case '"':
                    text.Append("\\\"");
                    break;
                case '\\':
                    text.Append("\\\\");
                    break;
                case '\n':
                    text.Append("\\n");
                    break;
                case '\r':
                    text.Append("\\r");
                    break;
                case '\t':
                    text.Append("\\t");
                    break;
                default:
                    if (char.IsControl(character) || character is '\u2028' or '\u2029')
                    {
                        text.Append(CultureInfo.InvariantCulture, $"\\u{(int)character:x4}");
                    }
                    else
                    {
                        text.Append(character);
                    }

                    break;
            }
        }

        text.Append('"');
    }
}
