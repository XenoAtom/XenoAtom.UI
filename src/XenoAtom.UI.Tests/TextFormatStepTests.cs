// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What a file has beside its letters: the encoding, the mark at its start and the line breaks.</summary>
[TestClass]
public class TextFormatStepTests
{
    [TestMethod]
    public void AnotherEncoding_IsAChange()
    {
        var document = new TextDocument("one\ntwo\n");
        Assert.IsFalse(document.IsModified);
        document.Format = document.Format with { HasByteOrderMark = true };
        Assert.IsTrue(document.IsModified, "The file would have other bytes.");
        document.Format = document.Format with { HasByteOrderMark = false };
        Assert.IsFalse(document.IsModified);
        document.Format = document.Format with { Encoding = TextEncoding.Utf16 };
        Assert.IsTrue(document.IsModified);
        document.MarkSaved();
        Assert.IsFalse(document.IsModified);

        // Only the next new line gets it, so the file has the same bytes.
        document.Format = document.Format with { LineBreak = LineBreak.CarriageReturnLineFeed };
        Assert.IsFalse(document.IsModified);
    }

    [TestMethod]
    public void UndoGivesNewLinesTheLineBreakOfBefore()
    {
        var document = new TextDocument("one\ntwo\n");
        using (document.BeginStep())
        {
            document.Replace(3, 1, "\r\n");
            document.Replace(8, 1, "\r\n");
            document.Format = document.Format with { LineBreak = LineBreak.CarriageReturnLineFeed };
        }

        // The encoding is no part of the step.
        document.Format = document.Format with { HasByteOrderMark = true };
        Assert.IsTrue(document.Undo());
        Assert.AreEqual("one\ntwo\n", document.CurrentSnapshot.ToString());
        Assert.AreEqual(new TextFormat(TextEncoding.Utf8, true, LineBreak.LineFeed), document.Format);
        Assert.IsTrue(document.Redo());
        Assert.AreEqual(new TextFormat(TextEncoding.Utf8, true, LineBreak.CarriageReturnLineFeed), document.Format);

        // A step that has not changed it leaves it alone.
        document.Insert(0, "x");
        document.Format = document.Format with { LineBreak = LineBreak.CarriageReturn };
        Assert.IsTrue(document.Undo());
        Assert.AreEqual(LineBreak.CarriageReturn, document.Format.LineBreak);
    }

    [TestMethod]
    public void WhatIsChangedWhileItSaves_IsStillAChange()
    {
        using var app = new Testing.TestApplication(() => new Window("Test"));
        var file = Path.Combine(Path.GetTempPath(), $"format-{Guid.NewGuid():N}.txt");
        try
        {
            File.WriteAllText(file, "one\n");
            TextDocument document = null!;
            app.Run(() => document = TextDocument.Open(new FileGrant(file)));
            app.WaitUntil(() => !document.IsLoading);
            Task<bool> save = null!;
            app.Run(() =>
            {
                document.Format = document.Format with { Encoding = TextEncoding.Utf16, HasByteOrderMark = true };
                Assert.IsTrue(document.IsModified);
                save = document.SaveAsync(new FileGrant(file));
                document.Format = document.Format with { Encoding = TextEncoding.Utf8 };
            });
            app.WaitUntil(() => save.IsCompleted);
            app.Run(() =>
            {
                Assert.IsTrue(save.Result);
                Assert.IsTrue(document.IsModified);
                document.Format = document.Format with { Encoding = TextEncoding.Utf16 };
                Assert.IsFalse(document.IsModified);
            });
            Assert.AreEqual("one\n", File.ReadAllText(file, Encoding.Unicode));
        }
        finally
        {
            File.Delete(file);
        }
    }
}
