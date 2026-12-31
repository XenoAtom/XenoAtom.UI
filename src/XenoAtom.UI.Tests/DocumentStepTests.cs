// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>The steps that an app makes itself.</summary>
[TestClass]
public sealed class DocumentStepTests
{
    [TestMethod]
    public void AStepThatOnlyChangesTheLineBreak_CanBeTakenBack()
    {
        var document = new TextDocument("one\ntwo\n");
        using (document.BeginStep())
        {
            document.Format = document.Format with { LineBreak = LineBreak.CarriageReturnLineFeed };
        }

        Assert.IsTrue(document.CanUndo);
        Assert.IsTrue(document.Undo());
        Assert.AreEqual(LineBreak.LineFeed, document.Format.LineBreak);
        Assert.IsTrue(document.Redo());
        Assert.AreEqual(LineBreak.CarriageReturnLineFeed, document.Format.LineBreak);
        Assert.AreEqual("one\ntwo\n", document.ToString());
        Assert.IsTrue(document.TakeBack());
        Assert.AreEqual(LineBreak.LineFeed, document.Format.LineBreak);
        Assert.IsFalse(document.CanUndo || document.CanRedo);

        // The encoding is no part of a step, and a step without a change is none.
        using (document.BeginStep())
        {
            document.Format = document.Format with { Encoding = TextEncoding.Utf16 };
        }

        Assert.IsFalse(document.CanUndo);
    }

    [TestMethod]
    public void AStepThatIsEndedTwice_DoesNotSpoilTheNextOne()
    {
        var document = new TextDocument("one");
        var step = document.BeginStep();
        document.Insert(0, "a");
        step.Dispose();
        step.Dispose();
        using (document.BeginStep())
        {
            document.Insert(0, "b");
            document.Insert(0, "c");
        }

        Assert.IsTrue(document.Undo());
        Assert.AreEqual("aone", document.ToString(), "Both are one step.");
        Assert.IsTrue(document.Undo());
        Assert.IsFalse(document.CanUndo);
    }
}
