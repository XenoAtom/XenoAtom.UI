// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>Several carets in one text.</summary>
[TestClass]
public sealed class EditorCaretsTests
{
    [TestMethod]
    public void Carets_ThatTouch_BecomeOne()
    {
        var carets = new EditorCarets();
        carets.Set([Select(10, 14), Select(2, 5), new(7)], main: 2);
        Assert.AreEqual("2-5 7 10-14", Write(carets));
        Assert.AreEqual(1, carets.MainIndex);

        // One at the end of a selection is in it. Two selections side by side stay two.
        carets.Add(new EditorSelection(5));
        Assert.AreEqual("2-5 7 10-14", Write(carets));
        Assert.AreEqual(0, carets.MainIndex);
        carets.Add(Select(14, 16));
        Assert.AreEqual("2-5 7 10-14 14-16", Write(carets));
        carets.Add(Select(12, 4));
        Assert.AreEqual("2-14 14-16", Write(carets));
        Assert.AreEqual(0, carets.MainIndex);
        carets.RemoveAt(0);
        carets.RemoveAt(0);
        Assert.AreEqual("14-16", Write(carets));
    }

    [TestMethod]
    public void RandomCarets_AreSorted_AndTheMainOneStays()
    {
        for (var seed = 0; seed < 300; seed++)
        {
            var random = new Random(seed);
            var items = Enumerable.Range(0, random.Next(1, 12)).Select(_ => random.Next(2) == 0 ? new EditorSelection(random.Next(60)) : Select(random.Next(60), random.Next(60))).ToArray();
            var main = random.Next(items.Length);
            var carets = new EditorCarets();
            carets.Set(items, main, items.Select(static item => (double)item.Start).ToArray());

            // The model: each character that is selected, and each place of a caret.
            var selected = new bool[60];
            foreach (var item in items)
            {
                selected.AsSpan(item.Start, item.Length).Fill(true);
            }

            var found = new bool[60];
            var last = -1;
            foreach (var item in carets.Items)
            {
                Assert.IsGreaterThanOrEqualTo(last, item.Start, $"seed {seed}");
                last = item.IsEmpty ? item.End + 1 : item.End;
                found.AsSpan(item.Start, item.Length).Fill(true);
            }

            CollectionAssert.AreEqual(selected, found, $"seed {seed}");
            Assert.IsTrue(carets.Main.Start <= items[main].Start && carets.Main.End >= items[main].End, $"seed {seed}");
            foreach (var item in items)
            {
                Assert.IsTrue(carets.Items.ToArray().Any(one => one.Start <= item.Start && one.End >= item.End), $"seed {seed}");
            }
        }
    }

    [TestMethod]
    public void ChangesOfSomebodyElse_MoveTheCarets()
    {
        var document = new TextDocument("one two three");
        var carets = new EditorCarets();
        carets.Set([new(0), Select(7, 4), new(13)], main: 2);
        Change(0, 0, "x");
        Assert.AreEqual("1 8-5< 14", Write(carets));

        // What comes at the edges of a selection is not in it.
        Change(5, 0, "(");
        Change(9, 0, ")");
        Assert.AreEqual("1 9-6< 16", Write(carets));
        Change(0, document.Length, "");
        Assert.AreEqual("0", Write(carets));

        void Change(int start, int length, string text)
        {
            document.Replace(start, length, text);
            Assert.IsTrue(document.TryGetChanges(document.Version - 1, out var changes));
            Assert.IsTrue(carets.Apply(changes));
        }
    }

    private static EditorSelection Select(int anchor, int caret) => new(anchor, new TextPosition(caret));

    private static string Write(EditorCarets carets)
        => string.Join(' ', carets.Items.ToArray().Select(static item => item.IsEmpty ? $"{item.Start}" : item.Caret.Index < item.Anchor ? $"{item.Anchor}-{item.Caret.Index}<" : $"{item.Anchor}-{item.Caret.Index}"));
}
