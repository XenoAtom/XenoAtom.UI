// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>The large text: its tree, its lines, its snapshots and its undo.</summary>
[TestClass]
public sealed class TextDocumentTests
{
    /// <summary>Two documents can have the same nodes. A change of one is never seen in the other one, or in its steps.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADocumentOfASnapshot_ChangesOnlyItself(bool isLoaded)
    {
        var first = new TextDocument("one two");
        first.Insert(3, ",");
        first.Insert(0, "> ");
        var content = new TextContent(first.CurrentSnapshot, first.Format);
        var second = isLoaded ? new TextDocument() : new TextDocument(content);
        if (isLoaded)
        {
            second.Load(content);
        }

        for (var i = 0; i < 8; i++)
        {
            second.Insert(1, "x");
            Assert.AreEqual("> one, two", first.ToString());
            Assert.AreEqual("> one, two", content.Snapshot.GetText(0, content.Snapshot.Length));
        }

        first.Insert(2, "y");
        Assert.AreEqual(">xxxxxxxx one, two", second.ToString());
        while (first.Undo())
        {
        }

        Assert.AreEqual("one two", first.ToString());
        while (second.Undo())
        {
        }

        Assert.AreEqual("> one, two", second.ToString());
    }

    private static readonly string[] s_words = ["a", "of", "\n", "\r", "\r\n", "\n\r", "word", "line\r\nline", "é", "日本", "👩‍💻", "\t", "{ }", "\r\r\n\n"];

    // The model is a string for each step.
    [TestMethod]
    [DataRow("", LineBreak.LineFeed)]
    [DataRow("one line", LineBreak.LineFeed)]
    [DataRow("a\r\nb\r\nc\nd", LineBreak.CarriageReturnLineFeed)]
    [DataRow("a\nb\nc\r\nd é 日本", LineBreak.LineFeed)]
    [DataRow("a\rb", LineBreak.CarriageReturn)]
    public void ADocumentMadeFromText_KeepsItsLineBreak(string text, LineBreak expected) => Assert.AreEqual(expected, new TextDocument(text).Format.LineBreak);

    [TestMethod]
    [DataRow(1, 20_000, 400)]
    [DataRow(2, 20_000, 400)]
    [DataRow(3, 4_000, 20_000)]
    public void RandomEdits_AreThoseOfAString(int seed, int actions, int usualLength)
    {
        var random = new Random(seed);
        var document = new TextDocument("The start\r\nof it.");
        var states = new List<string> { document.ToString() };
        var last = 0;
        var snapshots = new List<(TextSnapshot Snapshot, string Text)>();
        var seen = (Version: document.Version, Text: states[0]);
        for (var i = 0; i < actions; i++)
        {
            var text = states[last];
            switch (random.Next(100))
            {
                case < 10:
                    Assert.AreEqual(last > 0, document.CanUndo);
                    Assert.AreEqual(last > 0, document.Undo());
                    last = Math.Max(0, last - 1);
                    break;
                case < 18:
                    Assert.AreEqual(last < states.Count - 1, document.CanRedo);
                    Assert.AreEqual(last < states.Count - 1, document.Redo());
                    last = Math.Min(states.Count - 1, last + 1);
                    break;
                case < 25:
                    snapshots.Add((document.CurrentSnapshot, text));
                    if (snapshots.Count > 20)
                    {
                        snapshots.RemoveAt(random.Next(snapshots.Count));
                    }

                    break;
                case < 32:
                    using (document.BeginStep())
                    {
                        for (var count = random.Next(5); count > 0; count--)
                        {
                            text = Edit(document, text, random, usualLength);
                        }
                    }

                    Add(text);
                    break;
                default:
                    Add(Edit(document, text, random, usualLength));
                    break;
            }

            Verify(document, states[last], random);
            if (random.Next(10) == 0)
            {
                VerifyChanges(document, ref seen, states[last]);
                foreach (var (snapshot, old) in snapshots)
                {
                    Assert.AreEqual(old, snapshot.ToString());
                }
            }

            // The strings of all steps would take too much.
            if (states.Count > 300)
            {
                document.Load(new TextContent(new TextSnapshot(states[last]), document.Format));
                states = [states[last]];
                last = 0;
                seen = (document.Version, states[0]);
            }
        }

        void Add(string text)
        {
            if (document.UndoCount > last)
            {
                states.RemoveRange(last + 1, states.Count - last - 1);
                states.Add(text);
                last++;
            }
            else
            {
                Assert.AreEqual(states[last], text);
            }
        }
    }

    // What a view does: it moves the lines that it knows along the changes, and reads only those that are told.
    private static void VerifyChanges(TextDocument document, ref (int Version, string Text) seen, string text)
    {
        var lines = GetLines(seen.Text);
        var length = seen.Text.Length;
        Assert.IsTrue(document.TryGetChanges(seen.Version, out var changes));
        foreach (var change in changes)
        {
            Assert.IsTrue(change.Start >= 0 && change.Start + change.OldLength <= length, "The change is not in the text.");
            length += change.LengthDelta;
            lines.RemoveRange(change.FirstLineIndex, change.OldLineCount);
            lines.InsertRange(change.FirstLineIndex, new string?[change.NewLineCount]);
        }

        Assert.AreEqual(text.Length, length);
        var now = GetLines(text);
        Assert.HasCount(now.Count, lines);
        for (var i = 0; i < now.Count; i++)
        {
            if (lines[i] is { } kept)
            {
                Assert.AreEqual(now[i], kept, $"Line {i} has changed, and nobody was told.");
            }
        }

        seen = (document.Version, text);
    }

    // The lines with their line breaks.
    private static List<string?> GetLines(string text)
    {
        var lines = new List<string?>();
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n' || (text[i] == '\r' && (i + 1 == text.Length || text[i + 1] != '\n')))
            {
                lines.Add(text[start..(i + 1)]);
                start = i + 1;
            }
        }

        lines.Add(text[start..]);
        return lines;
    }

    private static string Edit(TextDocument document, string text, Random random, int usualLength)
    {
        var start = random.Next(text.Length + 1);
        var length = random.Next(4) switch
        {
            0 => 0,
            1 => Math.Min(random.Next(4), text.Length - start),
            _ => text.Length > usualLength ? random.Next(Math.Min(text.Length - start + 1, usualLength / 2)) : 0,
        };
        var added = random.Next(200) == 0 ? CreateText(random, usualLength * 2) : random.Next(5) == 0 ? "" : s_words[random.Next(s_words.Length)];
        document.Replace(start, length, added);
        return string.Concat(text.AsSpan(0, start), added, text.AsSpan(start + length));
    }

    private static string CreateText(Random random, int length)
    {
        var text = new System.Text.StringBuilder();
        while (text.Length < length)
        {
            text.Append(s_words[random.Next(s_words.Length)]);
        }

        return text.ToString();
    }

    private static void Verify(TextDocument document, string text, Random random)
    {
        document.Root?.Verify();
        Assert.AreEqual(text, document.ToString());
        var lines = GetLines(text);
        Assert.AreEqual(lines.Count, document.LineCount);

        var place = random.Next(text.Length + 1);
        var (index, start) = (0, 0);
        while (index < lines.Count - 1 && start + lines[index]!.Length <= place)
        {
            start += lines[index++]!.Length;
        }

        Assert.AreEqual(index, document.GetLineIndex(place));
        var line = document.GetLine(index);
        Assert.AreEqual(start, line.Start);
        Assert.AreEqual(lines[index]!.Length, line.Length + line.BreakLength);
        Assert.AreEqual(lines[index]!.TrimEnd('\r', '\n'), document.GetText(line));
        if (place < text.Length)
        {
            Assert.AreEqual(text[place], document[place]);
        }

        using var reader = document.ReadLines(index);
        for (var i = index; i < Math.Min(lines.Count, index + 5); i++)
        {
            Assert.IsTrue(reader.MoveNext());
            Assert.AreEqual(document.GetLine(i), reader.Line);
            Assert.AreEqual(document.GetText(reader.Line), reader.Text.ToString());
        }
    }

    [TestMethod]
    public void ReadLines_ReadsEachLineOfAnyLength()
    {
        // Lines longer than the memory of the reader, and line breaks at the ends of chunks.
        var random = new Random(5);
        var text = new System.Text.StringBuilder();
        while (text.Length < 400_000)
        {
            text.Append('x', random.Next(8) == 0 ? random.Next(40_000) : random.Next(80)).Append(random.Next(3) switch { 0 => "\n", 1 => "\r\n", _ => "\r" });
        }

        var expected = GetLines(text.ToString());
        var snapshot = new TextSnapshot(text.ToString());
        Assert.AreEqual(expected.Count, snapshot.LineCount);
        using var reader = snapshot.ReadLines(0);
        foreach (var line in expected)
        {
            Assert.IsTrue(reader.MoveNext());
            Assert.AreEqual(line!.Length, reader.Line.Length + reader.Line.BreakLength);
            Assert.AreEqual(line.TrimEnd('\r', '\n'), reader.Text.ToString());
            Assert.AreEqual(reader.Line, snapshot.GetLine(reader.Line.Index));
        }

        Assert.IsFalse(reader.MoveNext());
    }

    [TestMethod]
    public void AnEmptyText_HasOneLine()
    {
        var document = new TextDocument();
        Assert.AreEqual(0, document.Length);
        Assert.AreEqual(1, document.LineCount);
        Assert.AreEqual(default, document.GetLine(0));
        Assert.AreEqual(0, document.GetLineIndex(0));
        using var reader = document.ReadLines(0);
        Assert.IsTrue(reader.MoveNext());
        Assert.IsTrue(reader.Text.IsEmpty);
        Assert.IsFalse(reader.MoveNext());
        Assert.IsFalse(document.Undo());
        Assert.IsFalse(document.IsModified);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => document.GetLine(1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => document.Replace(0, 1, ""));
    }

    [TestMethod]
    public void IsModified_KnowsTheSavedText()
    {
        var document = new TextDocument("one");
        document.Insert(3, " two");
        Assert.IsTrue(document.IsModified);
        document.Undo();
        Assert.IsFalse(document.IsModified);
        document.Redo();
        document.MarkSaved();
        Assert.IsFalse(document.IsModified);
        document.Undo();
        Assert.IsTrue(document.IsModified);
        document.Redo();
        Assert.IsFalse(document.IsModified);

        // What was changed while the text was written is still to be saved.
        var written = new TextContent(document.CurrentSnapshot, document.Format);
        document.Insert(0, "x");
        document.MarkSaved(written);
        Assert.IsTrue(document.IsModified);
        document.Undo();
        Assert.IsFalse(document.IsModified);
    }

    [TestMethod]
    public void Typing_IsOneStep_UntilSomethingElseComes()
    {
        var document = new TextDocument("ab");
        Type(document, 0, "x", 0, [1]);
        Type(document, 0.1, "y", 0, [2]);
        Type(document, 0.2, "z", 0, [3]);
        Assert.AreEqual("axyzb", document.ToString());
        Assert.AreEqual(1, document.UndoCount);

        // After a pause it is another one.
        Type(document, 2, "!", 0, [4]);
        Assert.AreEqual(2, document.UndoCount);

        // So it is after the text was saved: undo comes back to the saved text.
        document.MarkSaved();
        Type(document, 2.1, "?", 0, [5]);
        Assert.AreEqual(3, document.UndoCount);
        document.Undo();
        Assert.IsFalse(document.IsModified);

        document.Undo();
        document.Undo();
        Assert.AreEqual("ab", document.ToString());
        document.Redo();
        Assert.AreEqual("axyzb", document.ToString());

        // A letter after a redo is no part of it.
        Type(document, 2.2, "w", 0, [4]);
        Assert.AreEqual(2, document.UndoCount);
    }

    [TestMethod]
    public void TypingAtSeveralPlaces_IsOneStep_WithTheRightChanges()
    {
        const string text = "one\ntwo\nthree\n";
        var document = new TextDocument(text);
        Type(document, 0, "a", 0, [0, 4, 8]);
        Type(document, 0.1, "\n", 0, [1, 6, 11]);
        Type(document, 0.2, "bc", 0, [2, 8, 14]);
        Assert.AreEqual("a\nbcone\na\nbctwo\na\nbcthree\n", document.ToString());
        Assert.AreEqual(1, document.UndoCount);

        var seen = (document.Version, document.ToString());
        document.Undo();
        Assert.AreEqual(text, document.ToString());
        Assert.IsTrue(document.TryGetChanges(seen.Version, out var changes));
        Assert.AreEqual(3, changes.Length, "Each place is one change, whatever was typed there.");
        VerifyChanges(document, ref seen, text);
        document.Redo();
        VerifyChanges(document, ref seen, "a\nbcone\na\nbctwo\na\nbcthree\n");
    }

    [TestMethod]
    public void BackspaceAndDelete_AreOneStep()
    {
        var document = new TextDocument("0123456789");
        Type(document, 0, "", 1, [4], EditKind.Backspace);
        Type(document, 0.1, "", 1, [3], EditKind.Backspace);
        Assert.AreEqual("01256789", document.ToString());
        Type(document, 0.2, "", 1, [3], EditKind.Delete);
        Type(document, 0.3, "", 2, [3], EditKind.Delete);
        Assert.AreEqual("01289", document.ToString());
        Assert.AreEqual(2, document.UndoCount);

        var seen = (document.Version, document.ToString());
        document.Undo();
        VerifyChanges(document, ref seen, "01256789");
        document.Undo();
        VerifyChanges(document, ref seen, "0123456789");
        document.Redo();
        VerifyChanges(document, ref seen, "01256789");
    }

    private static void Type(TextDocument document, double seconds, string text, int length, int[] places, EditKind kind = EditKind.Typing)
    {
        var ranges = Array.ConvertAll(places, place => new TextRange(place, place + length));
        document.BeginStep(kind, TimeSpan.FromSeconds(seconds), default, ranges, text.Length);
        var moved = 0;
        foreach (var range in ranges)
        {
            document.Replace(range.Start + moved, length, text);
            moved += text.Length - length;
        }

        document.EndStep(default);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void RandomAnswers_BelongToTheLastStep(int seed)
    {
        var random = new Random(seed);
        var document = new TextDocument("ab");
        var kept = (Snapshot: document.CurrentSnapshot, Text: "ab");
        var (seen, time, last) = ((document.Version, "ab"), TimeSpan.Zero, -1);
        var model = new AnswerModel(random, "ab")
        {
            Replace = (start, length, text) =>
            {
                var kind = length == 0 && text.Length == 1 ? EditKind.Typing : length == 1 && text.Length == 0 ? (start == last ? EditKind.Delete : EditKind.Backspace) : EditKind.Other;
                last = start;
                time += TimeSpan.FromMilliseconds(300);
                document.BeginStep(kind, time, default, [new TextRange(start, start + length)], text.Length);
                if (kind == EditKind.Other && length > 1)
                {
                    // Two changes in one step.
                    document.Remove(start, 1);
                    length--;
                }

                document.Replace(start, length, text);
                document.EndStep([new EditorSelection(start + text.Length)]);
            },
            Answer = (start, length, text) => document.Answer(start, length, text, [new EditorSelection(start)], 0),
            Undo = () => Assert.IsTrue(document.Undo()),
            Redo = () => Assert.IsTrue(document.Redo()),
            GetText = document.ToString,
            GetSteps = () => (document.UndoCount, document.CanRedo),
        };
        model.Check = text =>
        {
            VerifyChanges(document, ref seen, text);

            // Nobody changes a text that somebody else has.
            Assert.AreEqual(kept.Text, kept.Snapshot.ToString());
            if (random.Next(20) == 0)
            {
                kept = (document.CurrentSnapshot, text);
            }
        };
        model.Run(20_000);
    }

    [TestMethod]
    public void AnAnswerThatLeavesNothing_IsTheSavedText()
    {
        var document = new TextDocument("one two");
        document.Insert(7, "#");
        document.Answer(7, 1, "", default, 0);
        Assert.IsFalse(document.IsModified || document.CanUndo || document.CanRedo);
        document.Insert(7, "s");
        document.Undo();
        document.Insert(0, "#");
        Assert.IsFalse(document.CanRedo);
        document.Answer(0, 1, "", default, 0);
        Assert.IsTrue(document.CanRedo);
        document.Redo();
        Assert.AreEqual("one twos", document.ToString());
    }

    [TestMethod]
    public void Changes_AreForgotten_WhenThereAreTooMany()
    {
        var document = new TextDocument("text");
        var version = document.Version;
        for (var i = 0; i < 10_000; i++)
        {
            document.Insert(0, "a");
        }

        Assert.IsFalse(document.TryGetChanges(version, out _));
        Assert.IsTrue(document.TryGetChanges(document.Version - 100, out var changes));
        Assert.AreEqual(100, changes.Length);
        Assert.IsTrue(document.TryGetChanges(document.Version, out changes));
        Assert.IsTrue(changes.IsEmpty);
        Assert.IsFalse(document.TryGetChanges(document.Version + 1, out _));
    }

    [TestMethod]
    public void ARun_RunsAgain_AfterAChange()
    {
        var document = new TextDocument("one");
        var lines = new Computed<string>(() => $"{document.LineCount} {document.IsModified} {document.CanUndo}");
        Assert.AreEqual("1 False False", lines.Value);
        document.Insert(3, "\n");
        Assert.AreEqual("2 True True", lines.Value);
        document.MarkSaved();
        Assert.AreEqual("2 False True", lines.Value);
    }

    [TestMethod]
    [DoNotParallelize]
    public void ALetter_AllocatesNothing_WhileNobodyHasASnapshot()
    {
        var document = new TextDocument(string.Concat(Enumerable.Repeat("a line of a large text\n", 200_000)));
        var place = document.Length / 2;
        var time = 0.0;
        TextRange[] ranges = [default];
        TypeLetters(5000);
        var before = GC.GetAllocatedBytesForCurrentThread();
        TypeLetters(1000);
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.AreEqual(1, document.UndoCount);

        void TypeLetters(int count)
        {
            for (var i = 0; i < count; i++)
            {
                ranges[0] = new TextRange(place, place);
                document.BeginStep(EditKind.Typing, TimeSpan.FromSeconds(time += 0.01), default, ranges, 1);
                document.Insert(place++, "x");
                document.EndStep(default);
                _ = document.GetLine(document.GetLineIndex(place));
            }
        }
    }

    [TestMethod]
    public void AnotherThread_ReadsSnapshots_WhileTheTextChanges()
    {
        var document = new TextDocument(string.Concat(Enumerable.Range(0, 20_000).Select(static i => $"line {i}\n")));
        var random = new Random(9);
        var readers = new List<Task>();
        for (var i = 0; i < 200; i++)
        {
            var (snapshot, text) = (document.CurrentSnapshot, document.ToString());
            readers.Add(Task.Run(() => Assert.AreEqual(text, snapshot.ToString())));
            for (var edit = 0; edit < 50; edit++)
            {
                document.Replace(random.Next(document.Length - 20), random.Next(20), "abc\r\n");
            }
        }

        Task.WaitAll([.. readers]);
    }
}
