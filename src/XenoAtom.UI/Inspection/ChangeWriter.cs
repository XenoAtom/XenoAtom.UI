// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace XenoAtom.UI.Inspection;

/// <summary>Writes the entries of a <see cref="ChangeLog"/> as text.</summary>
internal static class ChangeWriter
{
    // Fewer than this stay on lines of their own, and only so many numbers are told.
    private const int MinJoined = 4;
    private const int MaxJoinedNumbers = 5;

    // What a group has read was asked again and is the same, or its window is hidden.
    private const string NotDrawn = ", not drawn again";

    /// <summary>Writes each scene, and below it what has led to it.</summary>
    public static string Write(IReadOnlyList<ChangeEntry> entries)
    {
        var text = new StringBuilder();
        var waiting = new List<ChangeEntry>();
        foreach (var entry in entries)
        {
            if (entry.Kind == ChangeKind.Scene)
            {
                Line(text, 0, entry);
                WriteTree(text, TakeFor(entry.Target.Number, waiting));
            }
            else
            {
                waiting.Add(entry);
            }
        }

        if (waiting.Count > 0)
        {
            Line(text, 0).Append("No scene yet");
            WriteTree(text, waiting);
        }

        return text.ToString();
    }

    /// <summary>Selects the scenes of one window, with what has led to them and what waits for the next one.</summary>
    public static ImmutableArray<ChangeEntry> Select(IReadOnlyList<ChangeEntry> entries, int window)
    {
        var selected = ImmutableArray.CreateBuilder<ChangeEntry>();
        var waiting = new List<ChangeEntry>();
        foreach (var entry in entries)
        {
            if (entry.Kind != ChangeKind.Scene)
            {
                waiting.Add(entry);
            }
            else if (TakeFor(entry.Target.Number, waiting) is var taken && entry.Target.Number == window)
            {
                selected.AddRange(taken);
                selected.Add(entry);
            }
        }

        selected.AddRange(TakeFor(window, waiting));
        return selected.DrainToImmutable();
    }

    /// <summary>Selects one scene of a window with what has led to it, or nothing when it is not in the entries.</summary>
    public static ImmutableArray<ChangeEntry> SelectScene(IReadOnlyList<ChangeEntry> entries, int window, long scene)
    {
        var selected = Select(entries, window);
        var end = selected.IndexOf(selected.LastOrDefault(entry => entry.Kind == ChangeKind.Scene && entry.Scene == scene));
        var start = end;
        while (start > 0 && selected[start - 1].Kind != ChangeKind.Scene)
        {
            start--;
        }

        return end < 0 ? [] : selected[start..(end + 1)];
    }

    /// <summary>Takes what has led to a scene of a window. What another window does stays, with its causes, until this one has a scene too.</summary>
    private static List<ChangeEntry> TakeFor(int window, List<ChangeEntry> waiting)
    {
        // The windows on which each entry has an effect. A cause comes before what it has caused.
        var windows = new Dictionary<long, HashSet<int>>();
        for (var i = waiting.Count - 1; i >= 0; i--)
        {
            var entry = waiting[i];
            var own = windows.GetValueOrDefault(entry.Number) ?? [];
            if (entry.Window != 0 && (own.Count == 0 || entry.Kind == ChangeKind.Run))
            {
                own.Add(entry.Window);
            }

            windows[entry.Number] = own;
            if (own.Count > 0 && entry.Cause != 0)
            {
                if (!windows.TryGetValue(entry.Cause, out var ofCause))
                {
                    windows.Add(entry.Cause, ofCause = []);
                }

                ofCause.UnionWith(own);
            }
        }

        foreach (var entry in waiting)
        {
            // What has done nothing stands beside what else its cause has done.
            if (windows[entry.Number].Count == 0 && windows.TryGetValue(entry.Cause, out var ofCause))
            {
                windows[entry.Number] = ofCause;
            }
        }

        var taken = waiting.FindAll(entry => windows[entry.Number] is var own && (own.Count == 0 || own.Contains(window)));
        waiting.RemoveAll(entry => windows[entry.Number].All(other => other == window));
        return taken;
    }

    public static string Write(in ChangeEntry entry)
    {
        var text = new StringBuilder();
        Write(text, entry);
        return text.ToString();
    }

    private static void WriteTree(StringBuilder text, List<ChangeEntry> entries)
    {
        // A cause comes before what it has caused, so one pass finds the depth of each.
        var depths = new Dictionary<long, int>();
        var children = new Dictionary<long, List<int>>();
        for (var i = 0; i < entries.Count; i++)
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
                for (var i = 0; i < list.Count; i++)
                {
                    var count = CountSame(list, i);
                    if (count >= MinJoined)
                    {
                        WriteJoined(Line(text, depth), entries, list, i, count);
                        i += count - 1;
                        continue;
                    }

                    Line(text, depth, entries[list[i]]);
                    WriteChildren(entries[list[i]].Number, depth + 1);
                }
            }
        }

        // The rows of a list are often drawn again one after the other, and would hide everything else.
        int CountSame(List<int> list, int start)
        {
            var first = entries[list[start]];
            var end = start;
            while (end < list.Count
                && entries[list[end]] is { Kind: ChangeKind.Run, Id: null, NewValue: null, Target.IsNone: false } entry
                && (entry.Run, entry.Subject, entry.Visuals, entry.IsRepeat) == (first.Run, first.Subject, first.Visuals, first.IsRepeat)
                && !children.ContainsKey(entry.Number))
            {
                end++;
            }

            return end - start;
        }
    }

    private static void WriteJoined(StringBuilder text, List<ChangeEntry> entries, List<int> list, int start, int count)
    {
        var first = entries[list[start]];
        text.Append(CultureInfo.InvariantCulture, $"{(first.IsRepeat ? "Again: " : "")}{first.Run} of {count} × {first.Subject}");
        if (first.Visuals > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $", {first.Visuals} {(first.Visuals == 1 ? "visual" : "visuals")} each");
        }
        else if (first.Run == RunKind.Record)
        {
            text.Append(NotDrawn);
        }

        text.Append(": ");
        for (var i = 0; i < Math.Min(count, MaxJoinedNumbers); i++)
        {
            text.Append(CultureInfo.InvariantCulture, $"{(i == 0 ? "" : ", ")}[{entries[list[start + i]].Target}]");
        }

        if (count > MaxJoinedNumbers)
        {
            text.Append(CultureInfo.InvariantCulture, $" … [{entries[list[start + count - 1]].Target}]");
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

    /// <summary>Writes an entry in one line, also when a name or an id has several.</summary>
    private static void Write(StringBuilder text, in ChangeEntry entry)
    {
        var start = text.Length;
        WriteEntry(text, entry);
        text.Replace('\n', ' ', start, text.Length - start);
    }

    private static void WriteEntry(StringBuilder text, in ChangeEntry entry)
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
                else if (entry.NewValue is null)
                {
                    // A recording can be without the values.
                    text.Append(" has changed");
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
                else if (entry.Run == RunKind.Record)
                {
                    text.Append(NotDrawn);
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
