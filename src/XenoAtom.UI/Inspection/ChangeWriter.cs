// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;

namespace XenoAtom.UI.Inspection;

/// <summary>Writes the entries of a <see cref="ChangeLog"/> as text.</summary>
internal static class ChangeWriter
{
    /// <summary>Writes each scene, and below it what has led to it.</summary>
    public static string Write(IReadOnlyList<ChangeEntry> entries)
    {
        var text = new StringBuilder();
        var start = 0;
        for (var i = 0; i <= entries.Count; i++)
        {
            if (i < entries.Count && entries[i].Kind != ChangeKind.Scene)
            {
                continue;
            }

            if (i < entries.Count)
            {
                Line(text, 0, entries[i]);
            }
            else if (start < i)
            {
                Line(text, 0).Append("No scene yet");
            }

            WriteTree(text, entries, start, i);
            start = i + 1;
        }

        return text.ToString();
    }

    public static string Write(in ChangeEntry entry)
    {
        var text = new StringBuilder();
        Write(text, entry);
        return text.ToString();
    }

    private static void WriteTree(StringBuilder text, IReadOnlyList<ChangeEntry> entries, int start, int end)
    {
        // A cause comes before what it has caused, so one pass finds the depth of each.
        var depths = new Dictionary<long, int>();
        var children = new Dictionary<long, List<int>>();
        for (var i = start; i < end; i++)
        {
            // The cause can be in an earlier scene, or have left the log.
            var cause = depths.ContainsKey(entries[i].Cause) ? entries[i].Cause : 0;
            depths.Add(entries[i].Number, 0);
            if (!children.TryGetValue(cause, out var list))
            {
                children.Add(cause, list = []);
            }

            list.Add(i);
        }

        WriteChildren(0, 1);

        void WriteChildren(long cause, int depth)
        {
            if (children.TryGetValue(cause, out var list))
            {
                foreach (var i in list)
                {
                    Line(text, depth, entries[i]);
                    WriteChildren(entries[i].Number, depth + 1);
                }
            }
        }
    }

    private static StringBuilder Line(StringBuilder text, int depth)
    {
        if (text.Length > 0)
        {
            text.Append('\n');
        }

        return text.Append(' ', depth * 2);
    }

    private static void Line(StringBuilder text, int depth, in ChangeEntry entry) => Write(Line(text, depth), entry);

    private static void Write(StringBuilder text, in ChangeEntry entry)
    {
        var culture = CultureInfo.InvariantCulture;
        switch (entry.Kind)
        {
            case ChangeKind.Input or ChangeKind.Tool:
                text.Append(entry.Name);
                if (entry.Subject.Length > 0)
                {
                    Subject(text.Append(" on "), entry);
                }

                break;
            case ChangeKind.Write:
                Subject(text, entry);
                text.Append('.').Append(entry.Name);
                if (entry.IsSecret)
                {
                    text.Append(": a secret");
                }
                else if (entry.OldValue is { } old)
                {
                    text.Append(": ").Append(old).Append(" → ").Append(entry.NewValue);
                }
                else
                {
                    text.Append(" → ").Append(entry.NewValue);
                }

                if (entry.Writer != RunKind.None)
                {
                    text.Append(culture, $", by {Name(entry.Writer)} of [{entry.WriterTarget}]");
                }

                break;
            case ChangeKind.Run:
                text.Append(entry.IsRepeat ? "Again: " : "").Append(entry.Run == RunKind.None ? "Run" : entry.Run.ToString()).Append(" of ");
                Subject(text, entry);
                if (entry.Visuals > 0)
                {
                    text.Append(culture, $", {entry.Visuals} {(entry.Visuals == 1 ? "visual" : "visuals")}");
                }

                if (entry.NewValue is { } size)
                {
                    text.Append(entry.OldValue == size ? ", same size " : ", ").Append(entry.OldValue is { } before && before != size ? $"{before} → {size}" : size);
                }

                break;
            case ChangeKind.Scene:
                text.Append(culture, $"Scene {entry.Scene} of ");
                Subject(text, entry);
                text.Append(culture, $", {entry.Time.TotalMilliseconds:0.00} ms after the first change");
                break;
        }
    }

    private static void Subject(StringBuilder text, in ChangeEntry entry)
    {
        text.Append(entry.Subject);
        if (entry.Id is { } id)
        {
            text.Append(" #").Append(id);
        }

        if (!entry.Target.IsNone)
        {
            text.Append(CultureInfo.InvariantCulture, $" [{entry.Target}]");
        }
    }

    private static string Name(RunKind kind) => kind switch
    {
        RunKind.Build => "the build",
        RunKind.Measure => "the measure",
        RunKind.Arrange => "the arrange",
        RunKind.Record => "the record",
        RunKind.Group => "the grouping",
        _ => "a run",
    };
}
