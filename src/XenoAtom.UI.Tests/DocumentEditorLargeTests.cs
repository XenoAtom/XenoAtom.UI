// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;
using static XenoAtom.UI.Tests.DocumentEditorTests;

namespace XenoAtom.UI.Tests;

/// <summary>An editor with a file of 100 MB, and with one that is still read. How long the steps take is measured by the benchmark <c>editor</c>, because tests share the computer.</summary>
[TestClass]
[DoNotParallelize]
public sealed class DocumentEditorLargeTests
{
    private const int Size = 100_000_000;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFileOf100MB_IsShownAndWrittenLikeASmallOne(bool wraps)
    {
        var path = Path.Combine(Path.GetTempPath(), $"xaui-{Guid.NewGuid():N}.txt");
        try
        {
            Write(path);
            var before = GC.GetTotalMemory(forceFullCollection: true);
            TextDocument? document = null;
            var editor = new CodeEditor(new TextDocument("")) { WrapsLines = wraps };
            using var app = Start(editor, new TestOptions { Threads = TestThreads.Two });
            app.Run(() => editor.Document = document = TextDocument.Open(new FileGrant(path)));
            app.WaitUntil(() => !document!.IsLoading);
            Assert.AreEqual(Size, document!.Length, 200);
            Assert.IsLessThan(2L * Size, GC.GetTotalMemory(forceFullCollection: true) - before);

            // The lines that came later are below the view, so nothing is made again for them.
            var rows = (int)(editor.ScrollPart.Viewport.Height / editor.Lines.RowHeight);
            Assert.IsLessThan(6 * rows, editor.Lines.MadeCount);
            foreach (var line in new[] { 1, document.LineCount / 2, document.LineCount })
            {
                app.Run(() => editor.GoTo(line));
                DocumentEditorViewTests.AssertView(editor);
                var made = editor.Lines.MadeCount;
                var work = app.CountWork(() => app.Type("a"));
                Assert.AreEqual(1, work.Scenes, $"line {line}: the letter is there in the next frame.");
                Assert.AreEqual("a", document.GetText(document.GetLine(line - 1).Start, 1));
                Assert.IsLessThanOrEqualTo(made + 2, editor.Lines.MadeCount, $"line {line}");
                DocumentEditorViewTests.AssertView(editor);
            }

            app.Run(() => editor.GoTo(document.LineCount / 3));
            Action down = () => editor.ScrollPart.ScrollBy(0, 57, Motion.None);
            Action up = () => editor.ScrollPart.ScrollBy(0, -57, Motion.None);
            var allocated = app.AllocationsByThread(() =>
            {
                for (var i = 0; i < 40; i++)
                {
                    app.Run(i < 20 ? down : up);
                }
            });
            Assert.AreEqual(0, allocated.Total, $"{allocated}");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void AFileThatIsStillRead_CanBeSeenAndScrolled_AndStaysWhereItIs()
    {
        var bytes = Encoding.UTF8.GetBytes(MakeLines(50_000));
        using var gate = new SemaphoreSlim(0);
        var editor = new CodeEditor(new TextDocument(""));
        using var app = Start(editor);
        TextDocument document = null!;
        app.Run(() => editor.Document = document = TextDocument.Open(new GatedFile(bytes, gate)));
        Assert.IsTrue(document.IsLoading);
        gate.Release();
        app.WaitUntil(() => document.Length > 0);
        Assert.IsTrue(document.IsLoading);
        StringAssert.StartsWith(GetShownText(editor), "Line 0");
        var count = document.LineCount;
        Assert.IsLessThan(20_000, count);

        app.PressKey(Key.PageDown);
        app.PressKey(Key.PageDown);
        app.PressKey(Key.Backspace);
        Assert.IsFalse(editor.CanEdit, "It cannot be written until all of it is there.");
        Assert.AreEqual(count, document.LineCount);
        var (line, offset, text) = (editor.Line, editor.ScrollPart.Offset, GetShownText(editor));
        Assert.IsGreaterThan(5, line);

        gate.Release(1000);
        app.WaitUntil(() => !document.IsLoading);
        Assert.AreEqual(50_000, document.LineCount);
        Assert.AreEqual((line, offset, text), (editor.Line, editor.ScrollPart.Offset, GetShownText(editor)));
        DocumentEditorViewTests.AssertView(editor);
        app.Type("x");
        Assert.AreEqual("x", document.GetText(document.GetLine(line - 1).Start, 1));
        Assert.IsTrue(editor.CanEdit);
    }

    /// <summary>Writes lines of different length, as code has them.</summary>
    private static void Write(string path)
    {
        using var writer = new StreamWriter(path);
        for (var (line, length) = (0, 0); length < Size; line++)
        {
            var text = (line % 5) switch
            {
                0 => "",
                1 => "    /// <summary>Gets the number of characters of a line, without its line break.</summary>",
                2 => "    {",
                3 => "        var value = Compute(source, 12, \"text\");",
                _ => "        return value.Length > 0 ? value : throw new InvalidOperationException(\"There is none.\");",
            };
            writer.Write(text);
            writer.Write('\n');
            length += text.Length + 1;
        }
    }

    /// <summary>A file of which a block comes each time that somebody opens the gate.</summary>
    private sealed class GatedFile(byte[] bytes, SemaphoreSlim gate) : FileGrant("notes.txt", path: null)
    {
        public override ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default) => new(new GatedStream(bytes, gate));

        public override ValueTask<FileStamp?> GetStampAsync(CancellationToken cancellationToken = default) => new((FileStamp?)null);
    }

    private sealed class GatedStream(byte[] bytes, SemaphoreSlim gate) : MemoryStream(bytes)
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Position % 65_536 == 0)
            {
                await gate.WaitAsync(cancellationToken);
            }

            return Read(buffer.Span[..(int)Math.Min(buffer.Length, 65_536 - (Position % 65_536))]);
        }
    }
}
