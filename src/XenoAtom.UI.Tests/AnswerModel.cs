// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;

namespace XenoAtom.UI.Tests;

/// <summary>Writes into a document at random, answers with other texts, and goes back and forth. The model has the text of each step.</summary>
internal sealed class AnswerModel(Random random, string first)
{
    private static readonly string[] s_words = ["a", "a", "b", "#", "\r", "\n", "\U0001F600", "ab", "a\r\nb"];

    // The text before the first step, and the one after each.
    private readonly List<string> _texts = [first];
    private readonly Stack<string> _undone = [];
    private Stack<string> _kept = [];

    public required Action<int, int, string> Replace { get; init; }

    public required Action<int, int, string> Answer { get; init; }

    public required Action Undo { get; init; }

    public required Action Redo { get; init; }

    public required Func<string> GetText { get; init; }

    public required Func<(int Count, bool CanRedo)> GetSteps { get; init; }

    /// <summary>Gets or sets what looks at the document after each act.</summary>
    public Action<string>? Check { get; set; }

    public void Run(int count)
    {
        var (dropped, extended) = (0, 0);
        for (var i = 0; i < count; i++)
        {
            var text = _texts[^1];
            var act = random.Next(100);
            if (act < 15 && _texts.Count > 1)
            {
                Undo();
                _undone.Push(text);
                _texts.RemoveAt(_texts.Count - 1);
                _kept.Clear();
            }
            else if (act < 25 && _undone.Count > 0)
            {
                Redo();
                _texts.Add(_undone.Pop());
                _kept.Clear();
            }
            else if (act < 55)
            {
                // The answer is about the whole text. Often it is the one before the last step.
                var answer = _texts.Count > 1 && random.Next(3) == 0 ? _texts[^2] : random.Next(2) == 0 ? text.Replace("#", "", StringComparison.Ordinal) : Edit(text, out _, out _, out _);
                if (answer == text)
                {
                    continue;
                }

                var change = new Text.TextAnswer(text, answer);
                Assert.AreEqual(answer, string.Concat(text.AsSpan(0, change.Start), change.Text.Span, text.AsSpan(change.Start + change.Length)));
                Answer(change.Start, change.Length, change.Text.ToString());
                _undone.Clear();
                _texts[^1] = answer;
                if (_texts.Count == 1)
                {
                    _kept.Clear();
                }
                else if (answer == _texts[^2])
                {
                    dropped++;
                    _texts.RemoveAt(_texts.Count - 1);
                    foreach (var item in _kept.Reverse())
                    {
                        _undone.Push(item);
                    }

                    _kept.Clear();
                }
            }
            else
            {
                var next = Edit(text, out var start, out var length, out var added);
                if (length == 0 && added.Length == 0)
                {
                    continue;
                }

                var steps = GetSteps().Count;
                Replace(start, length, added);
                if (GetSteps().Count > steps)
                {
                    _texts.Add(next);
                    _kept = new Stack<string>(_undone.Reverse());
                    _undone.Clear();
                }
                else
                {
                    Assert.IsEmpty(_undone, "A step has gone on after an undo.");
                    extended++;
                    _texts[^1] = next;
                }
            }

            Assert.AreEqual(_texts[^1], GetText());
            Assert.AreEqual((_texts.Count - 1, _undone.Count > 0), GetSteps());
            Check?.Invoke(_texts[^1]);
        }

        // It has met what it is for.
        Assert.IsGreaterThan(100, dropped);
        Assert.IsGreaterThan(100, extended);
    }

    private string Edit(string text, out int start, out int length, out string added)
    {
        // Mostly at the end, so that letters are beside each other. A long text becomes short again.
        start = random.Next(2) == 0 ? text.Length : random.Next(text.Length + 1);
        length = text.Length > 60 ? text.Length - start : random.Next(3) == 0 ? Math.Min(random.Next(4), text.Length - start) : 0;
        if (random.Next(5) == 0 && start > 0)
        {
            (start, length) = (start - 1, 1);
        }

        added = length > 0 && random.Next(2) == 0 ? "" : s_words[random.Next(s_words.Length)];
        return new StringBuilder(text).Remove(start, length).Insert(start, added).ToString();
    }
}
