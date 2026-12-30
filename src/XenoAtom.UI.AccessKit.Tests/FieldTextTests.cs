// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using static XenoAtom.Interop.accesskit;

namespace XenoAtom.UI.AccessKit.Tests;

[TestClass]
public class FieldTextTests
{
    [TestMethod]
    public void AText_HasCharactersAndWords()
    {
        var run = Create("one, Zoë 語🎹").Runs.Single();
        CollectionAssert.AreEqual(new byte[] { 1, 1, 1, 1, 1, 1, 1, 2, 1, 3, 4 }, run.Lengths);
        CollectionAssert.AreEqual(new byte[] { 0, 3, 5, 9, 10 }, run.WordStarts);
    }

    [TestMethod]
    public void AnEmptyText_HasAPart()
    {
        var text = Create("");
        Assert.AreEqual("", text.Runs.Single().Text);
        Assert.AreEqual(0, text.Find(text.Find(new SemanticSelection(0, 0)))!.Value.Start);
    }

    [TestMethod]
    [DataRow("a\nb", "a\n|b")]
    [DataRow("a\r\nb\n", "a\r\n|b\n|")]
    [DataRow("\n\n", "\n|\n|")]
    public void ALine_IsAPart(string text, string runs)
    {
        var field = Create(text);
        Assert.AreEqual(runs, string.Join('|', field.Runs.Select(static run => run.Text)));
        Assert.IsTrue(field.Runs.All(static run => !run.ContinuesLine));
    }

    [TestMethod]
    [DataRow(255, 1)]
    [DataRow(256, 2)]
    [DataRow(510, 2)]
    public void ALongLine_HasSeveralParts(int length, int count)
    {
        var text = Create(new string('w', length));
        Assert.HasCount(count, text.Runs);
        Assert.IsTrue(text.Runs.Skip(1).All(static run => run.ContinuesLine));
        Assert.AreEqual(length, text.Runs.Sum(static run => run.Text.Length));

        // Only the first part has the start of the word.
        Assert.IsTrue(text.Runs.Skip(1).All(static run => run.WordStarts.Length == 0));
    }

    [TestMethod]
    public void AVeryLongText_IsCut()
    {
        var text = Create(new string('w', (AccessId.MaxRuns + 2) * 255));
        Assert.HasCount(AccessId.MaxRuns, text.Runs);
        Assert.AreEqual(AccessId.MaxRuns * 255, text.Find(text.Find(new SemanticSelection(int.MaxValue - 10, 0)))!.Value.Start);
    }

    [TestMethod]
    public void ACharacterWithManySigns_ComesInPieces()
    {
        var text = Create("a" + new string('\u0301', 300) + "b");
        Assert.IsTrue(text.Runs.Single().Lengths.Length > 2);
        Assert.AreEqual(602, text.Runs.Single().Lengths.Sum(static length => length));
    }

    [TestMethod]
    public void HalfACharacter_IsOneSign()
    {
        // Such a text comes from a program that cuts it at the wrong place.
        var run = Create("a\ud83c").Runs.Single();
        CollectionAssert.AreEqual(new byte[] { 1, 3 }, run.Lengths);
    }

    [TestMethod]
    public void ASecret_HasNoWords() => CollectionAssert.AreEqual(new byte[] { 0 }, FieldText.Create(1, "•••••", isSecret: true).Runs.Single().WordStarts);

    [TestMethod]
    public void EachPlace_ComesBack()
    {
        const string Text = "Zoë\r\n語🎹 x\n";
        var text = Create(Text);
        foreach (var index in (int[])[0, 1, 2, 3, 5, 6, 8, 9, 10, 11])
        {
            var place = text.Find(new SemanticSelection(index, Text.Length - index) { IsBackward = true });
            Assert.AreEqual(new SemanticSelection(index, Text.Length - index) { IsBackward = index < Text.Length }, text.Find(place));
        }

        // The caret after the end of a line is in the next one.
        Assert.AreEqual(AccessId.GetRun(1, 1), text.Find(new SemanticSelection(5, 0)).focus.node);
        Assert.IsNull(text.Find(new accesskit_text_selection()));
        Assert.IsNull(text.Find(new accesskit_text_position { node = AccessId.GetRun(2, 0) }));
        Assert.AreEqual(5, text.Find(new accesskit_text_position { node = AccessId.GetRun(1, 0), character_index = 1000 }));
    }

    [TestMethod]
    public void AnId_KnowsItsNode()
    {
        var node = new Inspection.NodeRef(int.MaxValue, 5);
        var id = AccessId.Get(node);
        Assert.AreEqual(node, AccessId.GetNode(id));
        Assert.AreEqual(-1, AccessId.GetRun(id));
        Assert.AreEqual(node, AccessId.GetNode(AccessId.GetRun(id, AccessId.MaxRuns - 1)));
        Assert.AreEqual(AccessId.MaxRuns - 1, AccessId.GetRun(AccessId.GetRun(id, AccessId.MaxRuns - 1)));
        Assert.IsTrue(AccessId.GetNode(AccessId.GetAnnouncement(7)).IsNone);
        Assert.AreEqual(-1, AccessId.GetRun(AccessId.GetAnnouncement(7)));
    }

    private static FieldText Create(string text) => FieldText.Create(1, text, isSecret: false);
}
