// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>The text of an editor and its undo.</summary>
[TestClass]
public sealed class FieldDocumentTests
{
    private static readonly TimeSpan s_second = TimeSpan.FromSeconds(1);

    // The model is a string for each change. Undo goes to an earlier one, and redo to a later one.
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public void RandomEdits_AreThoseOfAString(int seed)
    {
        const int actions = 50_000;
        var random = new Random(seed);
        var document = new FieldDocument("The start.");
        var states = new List<string> { "The start." };
        var last = 0;
        var time = TimeSpan.Zero;
        var caret = 0;
        for (var i = 0; i < actions; i++)
        {
            time += TimeSpan.FromMilliseconds(random.Next(1, 700));
            var text = states[last];
            var action = random.Next(100);
            if (action < 6 && document.CanUndo)
            {
                caret = document.Undo().Caret.Index;
                var now = document.ToString();
                do
                {
                    Assert.IsGreaterThan(0, last--, "Undo has made a text that never was.");
                }
                while (states[last] != now);

                continue;
            }

            if (action < 10 && document.CanRedo)
            {
                caret = document.Redo().Caret.Index;
                var now = document.ToString();
                do
                {
                    Assert.IsLessThan(states.Count, ++last, "Redo has made a text that never was.");
                }
                while (states[last] != now);

                continue;
            }

            var (start, length, added, kind) = action switch
            {
                < 45 => (caret, 0, $"{(char)random.Next('a', 'z')}", EditKind.Typing),
                < 60 when caret > 0 => (caret - 1, 1, "", EditKind.Backspace),
                < 70 when caret < text.Length => (caret, 1, "", EditKind.Delete),
                < 74 => (random.Next(text.Length + 1), 0, $"{(char)random.Next('A', 'Z')}", EditKind.Typing),
                _ => (random.Next(text.Length + 1), 0, new string((char)random.Next('0', '9'), random.Next(12)), EditKind.Other),
            };
            if (kind == EditKind.Other)
            {
                length = Math.Min(random.Next(text.Length > 400 ? 200 : 14), text.Length - start);
            }

            if (random.Next(20) == 0)
            {
                document.EndStep();
            }

            caret = start + added.Length;
            if (length == 0 && added.Length == 0)
            {
                continue;
            }

            document.Replace(start, length, added, kind, new EditorSelection(start), new EditorSelection(caret), time);
            text = string.Concat(text.AsSpan(0, start), added, text.AsSpan(start + length));
            Assert.AreEqual(text, document.ToString());
            Assert.AreEqual(text.Length, document.Length);
            Assert.IsFalse(document.CanRedo);
            states.RemoveRange(last + 1, states.Count - last - 1);
            states.Add(text);
            last++;
        }

        var end = document.ToString();
        Assert.AreEqual(states[last], end);
        var redo = document.CanRedo;
        while (document.CanUndo)
        {
            document.Undo();
        }

        Assert.AreEqual(states[0], document.ToString());
        while (document.CanRedo)
        {
            document.Redo();
        }

        Assert.AreEqual(redo ? states[^1] : end, document.ToString());
    }

    [TestMethod]
    public void Letters_AreOneStep_UntilAPauseOrAMove()
    {
        var document = new FieldDocument();
        var time = Type(document, "ab", s_second);
        time = Type(document, "cd", time + FieldDocument.LongestPause + TimeSpan.FromMilliseconds(1));
        document.EndStep();
        Type(document, "ef", time);
        Assert.AreEqual(3, document.UndoCount);
        Assert.AreEqual(new EditorSelection(4), document.Undo());
        Assert.AreEqual("abcd", document.ToString());
        document.Undo();
        Assert.AreEqual("ab", document.ToString());
        document.Undo();
        Assert.AreEqual("", document.ToString());
        Assert.AreEqual(new EditorSelection(2), document.Redo());

        // What was taken back cannot come again after another change.
        Type(document, "x", time);
        Assert.IsFalse(document.CanRedo);
        Assert.AreEqual("abx", document.ToString());
    }

    [TestMethod]
    public void DeletedCharacters_AreOneStepForEachKey()
    {
        var document = new FieldDocument("abcdef");
        for (var i = 4; i > 2; i--)
        {
            document.Replace(i - 1, 1, "", EditKind.Backspace, new EditorSelection(i), new EditorSelection(i - 1), s_second);
        }

        document.Replace(2, 1, "", EditKind.Delete, new EditorSelection(2), new EditorSelection(2), s_second);
        document.Replace(2, 1, "", EditKind.Delete, new EditorSelection(2), new EditorSelection(2), s_second);
        Assert.AreEqual("ab", document.ToString());
        Assert.AreEqual(2, document.UndoCount);
        document.Undo();
        Assert.AreEqual("abef", document.ToString());
        Assert.AreEqual(new EditorSelection(4), document.Undo());
        Assert.AreEqual("abcdef", document.ToString());
    }

    [TestMethod]
    public void ReplacedWord_IsAStepOfItsOwn_WithItsSelection()
    {
        var document = new FieldDocument();
        Type(document, "one two", s_second);
        var selection = new EditorSelection(4, new TextPosition(7));
        document.Replace(4, 3, "2", EditKind.Other, selection, new EditorSelection(5), s_second);
        Type(document, "!", s_second, 5);
        Assert.AreEqual("one 2!", document.ToString());
        document.Undo();
        Assert.AreEqual(selection, document.Undo());
        Assert.AreEqual("one two", document.ToString());
    }

    [TestMethod]
    public void Load_ForgetsTheSteps()
    {
        var document = new FieldDocument();
        Type(document, "abc", s_second);
        document.Undo();
        document.Load("new");
        Assert.IsFalse(document.CanUndo);
        Assert.IsFalse(document.CanRedo);
        Assert.AreEqual("new", document.ToString());
        Assert.Throws<InvalidOperationException>(() => document.Undo());
        Assert.Throws<InvalidOperationException>(() => document.Redo());
        Assert.Throws<ArgumentOutOfRangeException>(() => document.Replace(2, 2, "", EditKind.Other, default, default, default));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.CopyTo(3, new char[1]));
    }

    [TestMethod]
    public void SecretText_IsWiped_WhereItWas()
    {
        var secret = new SecretText();
        secret.Load("melody");
        Assert.IsFalse(secret.CanUndo);
        var characters = secret.Characters;
        ref var first = ref System.Runtime.InteropServices.MemoryMarshal.GetReference(characters);
        var memory = System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpan(ref first, 64);
        secret.Replace(2, 2, "", EditKind.Other, default, default, default);
        Assert.AreEqual("medy", secret.Characters.ToString());
        Assert.AreEqual("medy" + new string('\0', 60), memory.ToString());
        Assert.IsFalse(secret.CanUndo || secret.CanRedo, "A step would keep what was there.");

        // More than there is room for. The first memory has nothing any more.
        secret.Load(new string('7', 100));
        Assert.AreEqual(new string('\0', 64), memory.ToString());
        Assert.AreEqual(100, secret.Length);
        Assert.IsFalse(secret.ToString().Contains('7'));
    }

    // Each edit and each answer has a text. Undo and redo go through those that are left, and never to one that was not taken.
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void RandomAnswers_BelongToTheLastStep(int seed)
    {
        var document = new FieldDocument("ab");
        var time = TimeSpan.Zero;
        var last = -1;
        new AnswerModel(new Random(seed), "ab")
        {
            Replace = (start, length, text) =>
            {
                // Most letters go behind the one before.
                var kind = length == 0 && text.Length == 1 ? EditKind.Typing : length == 1 && text.Length == 0 ? (start == last ? EditKind.Delete : EditKind.Backspace) : EditKind.Other;
                last = start;
                time += TimeSpan.FromMilliseconds(300);
                document.Replace(start, length, text, kind, default, new EditorSelection(start + text.Length), time);
            },
            Answer = (start, length, text) => document.Answer(start, length, text, new EditorSelection(start)),
            Undo = () => document.Undo(),
            Redo = () => document.Redo(),
            GetText = document.ToString,
            GetSteps = () => (document.UndoCount, document.CanRedo),
        }.Run(20_000);
    }

    /// <summary>Writes letters, one after the other.</summary>
    private static TimeSpan Type(FieldDocument document, string text, TimeSpan time, int at = -1)
    {
        foreach (var c in text)
        {
            var start = at < 0 ? document.Length : at++;
            time += TimeSpan.FromMilliseconds(100);
            document.Replace(start, 0, [c], EditKind.Typing, new EditorSelection(start), new EditorSelection(start + 1), time);
        }

        return time;
    }
}
