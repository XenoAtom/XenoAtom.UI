// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What an editor of files needs from a document: a file that is read again without a loss, and one that gets another name.</summary>
[TestClass]
public sealed class TextFileStepTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow("one\ntwo\nthree\n", "one\n2\nthree\n", 4, 7, "2")]
    [DataRow("one\n", "one\ntwo\n", 4, 4, "two\n")]
    [DataRow("aaaa", "aa", 2, 4, "")]
    [DataRow("", "new", 0, 0, "new")]
    [DataRow("old", "", 0, 3, "")]
    [DataRow("a\r\nb", "a\nb", 1, 3, "\n")]
    [DataRow("x👩y", "x👨y", 1, 3, "👨")]
    public void Reload_IsOneStep_WhenTheStepsStay(string before, string after, int start, int end, string inserted)
    {
        using var app = new TestApplication(() => new Window("Test"));
        var file = new MemoryFile("a.txt", before);
        RunAsync(app, async () =>
        {
            var document = TextDocument.Open(file, TestContext.CancellationToken);
            await document.Loading;
            document.Insert(0, "mine ");
            document.Undo();
            var snapshot = document.CurrentSnapshot;
            file.Text = after;
            Assert.IsTrue(await document.HasFileChangedAsync(TestContext.CancellationToken));
            await document.ReloadAsync(keepsSteps: true, TestContext.CancellationToken);
            Assert.AreEqual(after, document.ToString());
            Assert.IsFalse(document.IsModified || document.IsLoading);
            Assert.IsFalse(await document.HasFileChangedAsync(TestContext.CancellationToken));

            // Only what is different has changed, so carets and folds stay where they are.
            Assert.IsTrue(document.TryGetChanges(snapshot, out var changes));
            Assert.AreEqual(1, changes.Length);
            Assert.AreEqual((start, end - start, inserted.Length), (changes[0].Start, changes[0].OldLength, changes[0].NewLength));

            Assert.IsTrue(document.Undo());
            Assert.AreEqual(before, document.ToString());
            Assert.IsTrue(document.IsModified);
            Assert.IsTrue(document.Redo());
            Assert.IsFalse(document.IsModified);
        });
    }

    [TestMethod]
    public void Reload_TakesAFile_ForATextWithoutOne()
    {
        using var app = new TestApplication(() => new Window("Test"));
        var file = new MemoryFile("a.txt", "theirs");
        RunAsync(app, async () =>
        {
            var document = new TextDocument("mine");
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => document.ReloadAsync(keepsSteps: true, TestContext.CancellationToken));
            await document.ReloadAsync(file, keepsSteps: true, TestContext.CancellationToken);
            Assert.AreEqual(("theirs", false), (document.ToString(), document.IsModified));
            Assert.AreSame(file, document.File);
            Assert.AreEqual(file.Stamp, document.Stamp);
            Assert.IsTrue(document.Undo());
            Assert.AreEqual("mine", document.ToString());

            // A file that cannot be read changes nothing.
            var away = new MemoryFile("b.txt", "other") { IsAway = true };
            await Assert.ThrowsExactlyAsync<IOException>(() => document.ReloadAsync(away, keepsSteps: true, TestContext.CancellationToken));
            Assert.AreEqual(("mine", false), (document.ToString(), document.IsLoading));
            Assert.AreSame(file, document.File);
        });
    }

    [TestMethod]
    public void Reload_KeepsWhatTheUserHasWritten_ForUndo()
    {
        using var app = new TestApplication(() => new Window("Test"));
        var file = new MemoryFile("a.txt", "one\r\ntwo\r\n");
        RunAsync(app, async () =>
        {
            var document = TextDocument.Open(file, TestContext.CancellationToken);
            await document.Loading;
            document.Insert(0, "mine ");
            file.Text = "one\ntheirs\n";
            await document.ReloadAsync(keepsSteps: true, TestContext.CancellationToken);
            Assert.AreEqual("one\ntheirs\n", document.ToString());
            Assert.AreEqual(LineBreak.LineFeed, document.Format.LineBreak);
            document.Undo();
            Assert.AreEqual("mine one\r\ntwo\r\n", document.ToString());
            document.Undo();
            Assert.AreEqual("one\r\ntwo\r\n", document.ToString());

            // The same text again is no step, and what comes back is saved.
            document.Redo();
            document.Redo();
            file.Text = "one\ntheirs\n";
            await document.ReloadAsync(keepsSteps: true, TestContext.CancellationToken);
            Assert.IsFalse(document.IsModified || document.CanRedo);
            document.Undo();
            Assert.AreEqual("mine one\r\ntwo\r\n", document.ToString());
        });
    }

    [TestMethod]
    public void Reload_BeginsAgain_WhenTheFileWasNotReadToItsEnd()
    {
        using var app = new TestApplication(() => new Window("Test"));
        var file = new MemoryFile("a.txt", "one") { IsAway = true };
        RunAsync(app, async () =>
        {
            var document = TextDocument.Open(file, TestContext.CancellationToken);
            await Assert.ThrowsExactlyAsync<IOException>(() => document.Loading);
            file.IsAway = false;
            await document.ReloadAsync(keepsSteps: true, TestContext.CancellationToken);
            Assert.AreEqual("one", document.ToString());
            Assert.IsFalse(document.CanUndo || document.IsModified || document.IsReadOnly);
        });
    }

    [TestMethod]
    public void AnotherName_KeepsTheTextAndItsSteps()
    {
        using var app = new TestApplication(() => new Window("Test"));
        var file = new MemoryFile("a.txt", "one");
        RunAsync(app, async () =>
        {
            var document = TextDocument.Open(file, TestContext.CancellationToken);
            await document.Loading;
            Assert.AreEqual(file.Stamp, document.Stamp);
            document.Insert(3, " more");
            // Somebody has moved the file. It is the same one, with the same date.
            var moved = new MemoryFile("b.txt", "one") { Stamp = file.Stamp };
            document.MoveTo(moved);
            Assert.AreSame(moved, document.File);
            Assert.IsTrue(document.IsModified && document.CanUndo);
            Assert.IsFalse(await document.HasFileChangedAsync(TestContext.CancellationToken));
            Assert.IsTrue(await document.SaveAsync(moved, TestContext.CancellationToken));
            Assert.AreEqual("one more", moved.Text);
            Assert.AreEqual("one", file.Text);
            Assert.AreEqual(moved.Stamp, document.Stamp);

            moved.Text = "theirs";
            document.Insert(0, "!");
            Assert.IsFalse(await document.SaveAsync(moved, TestContext.CancellationToken));
            Assert.ThrowsExactly<ArgumentNullException>(() => document.MoveTo(null!));
            Assert.ThrowsExactly<InvalidOperationException>(() => new TextDocument("new").MoveTo(moved));
        });
    }

    private static void RunAsync(TestApplication app, Func<Task> action)
    {
        var task = Task.CompletedTask;
        app.Run(() => task = action());
        app.WaitUntil(() => task.IsCompleted);
        task.GetAwaiter().GetResult();
    }

    /// <summary>A file in memory. Each new text gives it another date.</summary>
    private sealed class MemoryFile(string name, string text) : FileGrant(name, path: null)
    {
        private string _text = text;

        public string Text
        {
            get => _text;
            set => (_text, Stamp) = (value, new FileStamp(value.Length, Stamp.LastWriteTime.AddSeconds(1)));
        }

        public FileStamp Stamp { get; set; } = new(text.Length, DateTimeOffset.UnixEpoch);

        public bool IsAway { get; set; }

        public override ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default)
            => IsAway ? throw new IOException("It is away.") : new(new MemoryStream(Encoding.UTF8.GetBytes(_text)));

        public override async ValueTask ReplaceAsync(Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken = default)
        {
            using var stream = new MemoryStream();
            await write(stream, cancellationToken);
            Text = Encoding.UTF8.GetString(stream.ToArray());
        }

        public override ValueTask<FileStamp?> GetStampAsync(CancellationToken cancellationToken = default) => new(IsAway ? null : Stamp);
    }
}
