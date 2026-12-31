// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>Who hears at once that a document changes reads it while it still has its old text. What it reads fits together, and is right afterwards. The same for a step or a save that comes to nothing.</summary>
[TestClass]
public sealed class DocumentWatchedTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void ASnapshotOfThisMoment_HasTheVersionOfItsText()
    {
        var document = new TextDocument("old");
        TextSnapshot? snapshot = null;
        var isKnown = false;
        var count = -1;
        using var listener = new Listener(() => _ = document.Version, () =>
        {
            snapshot = document.CurrentSnapshot;
            isKnown = document.TryGetChanges(0, out var changes);
            count = changes.Length;
        });
        listener.Update();
        document.Insert(0, "x");
        Assert.AreEqual("old", snapshot!.ToString());
        Assert.AreEqual((true, 0), (isKnown, count), "Nothing has changed at this moment.");
        Assert.AreEqual("xold", document.CurrentSnapshot.ToString());
        Assert.IsTrue(document.TryGetChanges(snapshot, out var since));
        Assert.AreEqual(1, since.Length);
        Assert.AreNotEqual(snapshot.Version, document.CurrentSnapshot.Version);
    }

    [TestMethod]
    public void AStepThatIsTakenBack_HasNeverBeen()
    {
        var document = new TextDocument("one");
        Assert.IsFalse(document.TakeBack());
        document.Insert(3, " two");
        document.Undo();
        document.MarkSaved();
        document.Replace(0, 3, "failed");
        Assert.IsTrue(document.TakeBack());
        Assert.AreEqual(("one", false, false), (document.ToString(), document.IsModified, document.CanUndo));
        Assert.IsTrue(document.Redo());
        Assert.AreEqual("one two", document.ToString());
        using (document.BeginStep())
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => document.TakeBack());
        }
    }

    [TestMethod]
    public void TheCarets_FitTheTextInEachChangeOfAStep()
    {
        var document = new TextDocument("0123456789abcdefghijklmn");
        var editor = new CodeEditor(document);
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 200, Content = editor });
        app.Run(() => editor.SelectRange(14, 24));
        var seen = new List<string>();
        app.Run(() =>
        {
            using var listener = new Listener(() => _ = document.Version, () => seen.Add(new Computed<string>(() => $"{document.Length}:{editor.MainCaret.Start}-{editor.MainCaret.End}:{editor.GetSelectedText()}").Value));
            listener.Update();
            using (document.BeginStep())
            {
                document.Remove(0, 12);
                listener.Update();
                document.Remove(0, 5);
                listener.Update();
                document.Remove(0, 7);
            }
        });
        CollectionAssert.AreEqual((string[])["24:14-24:efghijklmn", "12:2-12:efghijklmn", "7:0-7:hijklmn"], seen);
        app.Run(() => Assert.AreEqual((0, 0), (editor.MainCaret.Start, editor.MainCaret.End)));
    }

    [TestMethod]
    public void AFileThatIsReadAgain_WithTheSameText_IsToldWhenAllIsThere()
    {
        var path = Path.Combine(Path.GetTempPath(), $"xenoatom-ui-{Guid.NewGuid():N}.txt");
        File.WriteAllText(path, "one\n");
        try
        {
            using var app = new TestApplication(static () => new Window("Test") { Width = 200, Height = 100 });
            TextDocument document = null!;
            app.Run(() => document = TextDocument.Open(new FileGrant(path)));
            app.WaitUntil(() => document.Loading.IsCompleted);
            Computed<(bool, bool, TextEncoding)> state = null!;
            Listener listener = null!;
            Task reading = null!;
            app.Run(() =>
            {
                document.Format = document.Format with { Encoding = TextEncoding.Utf16 };
                state = new Computed<(bool, bool, TextEncoding)>(() => (document.IsLoading, document.IsModified, document.Format.Encoding));
                listener = new Listener(() => _ = state.Value, () => _ = state.Value);
                listener.Update();
                reading = document.ReloadAsync(keepsSteps: true, TestContext.CancellationToken);
                listener.Update();
            });
            app.WaitUntil(() => reading.IsCompleted);
            app.Run(() =>
            {
                Assert.AreEqual((false, false, TextEncoding.Utf8), (document.IsLoading, document.IsModified, document.Format.Encoding));
                Assert.AreEqual((false, false, TextEncoding.Utf8), state.Value);
                listener.Dispose();
            });
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void AnotherProgramThatWritesJustAfterASave_IsSeen()
    {
        using var app = new TestApplication(static () => new Window("Test") { Width = 200, Height = 100 });
        var file = new SharedFile("start");
        TextDocument document = null!;
        Task<bool> saving = null!;
        Task<bool> looking = null!;
        app.Run(() => document = TextDocument.Open(file));
        app.WaitUntil(() => document.Loading.IsCompleted);
        file.IsBusy = true;
        app.Run(() =>
        {
            document.Insert(0, "mine ");
            saving = document.SaveAsync(file, TestContext.CancellationToken);
        });
        app.WaitUntil(() => saving.IsCompleted);
        Assert.IsTrue(saving.Result);
        app.Run(() => looking = document.HasFileChangedAsync(TestContext.CancellationToken));
        app.WaitUntil(() => looking.IsCompleted);
        Assert.IsTrue(looking.Result, "The stamp was the one of the other program.");
        app.Run(() =>
        {
            document.Insert(0, "more ");
            saving = document.SaveAsync(file, TestContext.CancellationToken);
        });
        app.WaitUntil(() => saving.IsCompleted);
        Assert.IsFalse(saving.Result);
        Assert.AreEqual("a text of somebody else", file.Text);
    }

    /// <summary>Does something at once when what it has read changes.</summary>
    private sealed class Listener(Action read, Action act) : Run
    {
        protected override void Execute() => read();

        protected override void OnInvalidated(in RunInvalidation invalidation) => act();
    }

    /// <summary>A file into which somebody else writes as soon as the app has written it.</summary>
    private sealed class SharedFile(string text) : FileGrant("shared.txt", path: null)
    {
        public string Text { get; private set; } = text;

        public bool IsBusy { get; set; }

        public override ValueTask<FileStamp?> GetStampAsync(CancellationToken cancellationToken = default) => new(new FileStamp(Text.Length, DateTimeOffset.UnixEpoch));

        public override ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default) => new(new MemoryStream(Encoding.UTF8.GetBytes(Text)));

        public override async ValueTask ReplaceAsync(Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken = default)
        {
            using var stream = new MemoryStream();
            await write(stream, cancellationToken);
            Text = IsBusy ? "a text of somebody else" : Encoding.UTF8.GetString(stream.ToArray());
        }
    }
}
