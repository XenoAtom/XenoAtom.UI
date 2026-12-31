// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>One step can change many places, such as when each line of a large text is indented.</summary>
[TestClass]
[DoNotParallelize]
public sealed class TextManyEditsTests
{
    private const int LineCount = 20_000;
    private const string Line = "var value = 1;\n";

    [TestMethod]
    [DataRow("from the end")]
    [DataRow("from the start")]
    [DataRow("anywhere")]
    public void EachLineIsIndented_WithoutACopyOfTheTreeForEachOne(string order)
    {
        var document = new TextDocument(string.Concat(Enumerable.Repeat(Line, LineCount)));
        var before = document.CurrentSnapshot;
        var lines = Enumerable.Range(0, LineCount).ToArray();
        switch (order)
        {
            case "from the end":
                Array.Reverse(lines);
                break;
            case "anywhere":
                new Random(5).Shuffle(lines);
                break;
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread();
        using (document.BeginStep())
        {
            foreach (var line in lines)
            {
                document.Insert(document.GetLine(line).Start, "    ");
            }
        }

        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        document.Root!.Verify();
        Assert.AreEqual(string.Concat(Enumerable.Repeat("    " + Line, LineCount)), document.ToString());
        Assert.IsLessThan(500 * LineCount, allocated, $"{allocated / LineCount} bytes for each line");

        // What somebody has kept is as it was.
        before.Root!.Verify();
        Assert.AreEqual(Line.Length * LineCount, before.Length);
        Assert.IsTrue(document.Undo());
        Assert.AreEqual(before.ToString(), document.ToString());
    }
}
