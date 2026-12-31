// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>Reading and writing the files of a large text.</summary>
[TestClass]
public sealed class TextFileTests
{
    private static readonly UTF8Encoding s_utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(TextEncoding.Utf8, false)]
    [DataRow(TextEncoding.Utf8, true)]
    [DataRow(TextEncoding.Utf16, true)]
    [DataRow(TextEncoding.Utf16BigEndian, true)]
    [DataRow(TextEncoding.Latin1, false)]
    public async Task AFile_IsTheSame_AfterItWasReadAndWritten(TextEncoding encoding, bool hasMark)
    {
        var random = new Random(3);
        var text = new StringBuilder();
        string[] words = encoding == TextEncoding.Latin1 ? ["word ", "é", "ÿ", "\r\n", "\n", "\r"] : ["word ", "é", "日本", "👩‍💻", "\u2028", "\r\n", "\n", "\r"];

        // Characters of several bytes are at each place of the ends of the blocks.
        foreach (var length in new[] { 0, 1, 5, 65_535, 65_536, 65_537, 200_000, 400_001 })
        {
            while (text.Length < length)
            {
                text.Append(words[random.Next(words.Length)]);
            }

            var characters = text.ToString();
            Encoding reference = encoding switch
            {
                TextEncoding.Utf8 => new UTF8Encoding(hasMark),
                TextEncoding.Utf16 => new UnicodeEncoding(bigEndian: false, byteOrderMark: true),
                TextEncoding.Utf16BigEndian => new UnicodeEncoding(bigEndian: true, byteOrderMark: true),
                _ => Encoding.Latin1,
            };
            byte[] bytes = [.. reference.GetPreamble(), .. reference.GetBytes(characters)];
            var content = await TextContent.ReadAsync(new SlowStream(bytes), TestContext.CancellationToken);
            Assert.AreEqual(characters, content.Snapshot.ToString());
            content.Snapshot.Root?.Verify();
            Assert.AreEqual(hasMark, content.Format.HasByteOrderMark);
            if (hasMark || length > 100)
            {
                Assert.AreEqual(encoding, content.Format.Encoding);
            }

            var written = new MemoryStream();
            await content.WriteAsync(written, TestContext.CancellationToken);
            CollectionAssert.AreEqual(bytes, written.ToArray());
        }
    }

    [TestMethod]
    public async Task WrongBytes_StayTheSame()
    {
        var random = new Random(4);
        for (var i = 0; i < 60; i++)
        {
            // Mostly right, with bytes between that are not, also at the ends of the blocks.
            var bytes = new List<byte>(s_utf8.GetBytes("日本 first "));
            while (bytes.Count < 140_000)
            {
                bytes.AddRange(random.Next(40) == 0 ? [(byte)random.Next(1, 256)] : s_utf8.GetBytes("日本 é 👩‍💻\n"));
            }

            byte[] all = [.. bytes];
            var content = await TextContent.ReadAsync(new MemoryStream(all), TestContext.CancellationToken);
            Assert.AreEqual(TextEncoding.Utf8, content.Format.Encoding);
            var written = new MemoryStream();
            await content.WriteAsync(written, TestContext.CancellationToken);
            CollectionAssert.AreEqual(all, written.ToArray());
        }
    }

    [TestMethod]
    public async Task HalfOfACharacter_DoesNotStopTheSaving()
    {
        var written = new MemoryStream();
        await new TextContent(new TextSnapshot("a\uD83Db"), default).WriteAsync(written, TestContext.CancellationToken);
        Assert.AreEqual("a\uFFFDb", s_utf8.GetString(written.ToArray()));
    }

    [TestMethod]
    [DataRow("a\nb\nc\r\n", LineBreak.LineFeed)]
    [DataRow("a\r\nb\r\nc\n", LineBreak.CarriageReturnLineFeed)]
    [DataRow("a\rb\r", LineBreak.CarriageReturn)]
    [DataRow("a", LineBreak.LineFeed)]
    public async Task ANewLine_GetsTheUsualLineBreak(string text, LineBreak expected)
    {
        var content = await TextContent.ReadAsync(new MemoryStream(s_utf8.GetBytes(text)), TestContext.CancellationToken);
        Assert.AreEqual(expected, content.Format.LineBreak);
        Assert.AreEqual(text, content.Snapshot.ToString());
    }

    /// <summary>The two characters of a line break are in two blocks of the file.</summary>
    [TestMethod]
    [DataRow(TextEncoding.Utf8, "a", 65_535)]
    [DataRow(TextEncoding.Latin1, "a", 65_535)]
    [DataRow(TextEncoding.Utf8, "é", 32_767)]
    [DataRow(TextEncoding.Utf16, "a", 32_767)]
    public async Task ANewLine_GetsTheUsualLineBreak_AlsoAtTheEndOfABlock(TextEncoding encoding, string letter, int count)
    {
        Encoding reference = encoding switch
        {
            TextEncoding.Utf8 => s_utf8,
            TextEncoding.Utf16 => new UnicodeEncoding(bigEndian: false, byteOrderMark: false),
            _ => Encoding.Latin1,
        };
        for (var more = -2; more <= 2; more++)
        {
            var text = string.Concat(Enumerable.Repeat(letter, count + more)) + "\r\nmore\r\n";
            var content = await TextContent.ReadAsync(new MemoryStream(reference.GetBytes(text)), encoding, TestContext.CancellationToken);
            Assert.AreEqual(LineBreak.CarriageReturnLineFeed, content.Format.LineBreak);
            Assert.AreEqual(text, content.Snapshot.ToString());
            Assert.AreEqual(3, content.Snapshot.LineCount);
        }
    }

    [TestMethod]
    public async Task BinaryFiles_AreRefused()
    {
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => TextContent.ReadAsync(new MemoryStream([0x7F, 0x45, 0x4C, 0x46, 0, 0, 1]), TestContext.CancellationToken));

        // Who names an encoding wants to see it.
        var content = await TextContent.ReadAsync(new MemoryStream([65, 0, 0xFF]), TextEncoding.Latin1, TestContext.CancellationToken);
        Assert.AreEqual("A\0\u00FF", content.Snapshot.ToString());
    }

    [TestMethod]
    public async Task Latin1_SaysWhichCharacterItDoesNotHave()
    {
        var content = new TextContent(new TextSnapshot("one\ntwo €"), new TextFormat(TextEncoding.Latin1, HasByteOrderMark: false, LineBreak.LineFeed));
        var error = await Assert.ThrowsExactlyAsync<InvalidDataException>(() => content.WriteAsync(new MemoryStream(), TestContext.CancellationToken));
        Assert.AreEqual("Latin-1 does not have the character U+20AC in line 2.", error.Message);
    }

    [TestMethod]
    public void Open_ShowsTheFirstPart_BeforeTheRestIsThere()
    {
        using var app = Create();
        var bytes = s_utf8.GetBytes(string.Concat(Enumerable.Range(0, 50_000).Select(static i => $"line {i}\r\n")));
        using var gate = new SemaphoreSlim(0);
        var file = new GivenFile(() => new SlowStream(bytes, gate));
        RunAsync(app, async () =>
        {
            var document = TextDocument.Open(file, TestContext.CancellationToken);
            Assert.IsTrue(document.IsLoading);
            Assert.IsTrue(document.IsReadOnly);
            Assert.AreEqual(0, document.Length);
            gate.Release();
            while (document.Length == 0)
            {
                // A turn that only posts the next one would never let the app rest.
                await Task.Delay(1);
            }

            Assert.IsTrue(document.IsLoading);
            Assert.AreEqual("line 0", document.GetText(document.GetLine(0)));
            Assert.IsTrue(document.LoadProgress is > 0 and < 1);
            Assert.IsFalse(document.IsModified);
            Assert.ThrowsExactly<InvalidOperationException>(() => document.Insert(0, "x"));

            var version = document.Version;
            var length = document.Length;
            gate.Release(100);
            await document.Loading;
            Assert.IsFalse(document.IsLoading);
            Assert.IsNull(document.LoadProgress);
            Assert.AreEqual(50_001, document.LineCount);
            Assert.AreEqual(bytes.Length, document.Length);
            Assert.AreEqual(LineBreak.CarriageReturnLineFeed, document.Format.LineBreak);
            Assert.IsFalse(document.IsModified);
            Assert.IsFalse(document.CanUndo);
            document.Root!.Verify();

            // A view gets the new lines as changes at the end.
            Assert.IsTrue(document.TryGetChanges(version, out var changes));
            Assert.AreEqual(length, changes[0].Start);
            document.Insert(0, "x");
            document.Undo();
            Assert.IsFalse(document.IsModified);
        });
    }

    [TestMethod]
    public void AFileThatCannotBeRead_StaysAsItIs()
    {
        using var app = Create();
        RunAsync(app, async () =>
        {
            var document = TextDocument.Open(new GivenFile(() => new SlowStream(new byte[200_000].Select(static _ => (byte)'a').ToArray(), failsAt: 100_000)), TestContext.CancellationToken);
            await Assert.ThrowsExactlyAsync<IOException>(() => document.Loading);
            Assert.IsInstanceOfType<IOException>(document.LoadError);
            Assert.IsFalse(document.IsLoading);
            Assert.IsTrue(document.IsReadOnly);
            Assert.AreEqual(65_536, document.Length);
            Assert.ThrowsExactly<InvalidOperationException>(() => document.Insert(0, "x"));
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => document.SaveAsync(document.File!, TestContext.CancellationToken));

            var missing = TextDocument.Open(new FileGrant(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())), TestContext.CancellationToken);
            await Assert.ThrowsExactlyAsync<FileNotFoundException>(() => missing.Loading);

            using var cancellation = new CancellationTokenSource();
            using var gate = new SemaphoreSlim(1);
            var canceled = TextDocument.Open(new GivenFile(() => new SlowStream(new byte[200_000], gate)), TextEncoding.Latin1, cancellation.Token);
            await cancellation.CancelAsync();
            await Assert.ThrowsAsync<OperationCanceledException>(() => canceled.Loading);
            Assert.IsTrue(canceled.IsReadOnly);
        });
    }

    [TestMethod]
    public void Save_ReplacesTheFile_AndKeepsWhatItIs()
    {
        using var folder = new Folder();
        var path = folder.Write("notes.txt", "one\r\ntwo\r\n");
        var link = Path.Combine(folder.Path, "link.txt");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.OtherWrite);
            File.CreateSymbolicLink(link, "notes.txt");
        }

        using var app = Create();
        RunAsync(app, async () =>
        {
            var file = new FileGrant(OperatingSystem.IsWindows() ? path : link);
            var document = TextDocument.Open(file, TestContext.CancellationToken);
            await document.Loading;
            document.Insert(5, "1½");
            Assert.IsTrue(await document.SaveAsync(file, TestContext.CancellationToken));
            Assert.IsFalse(document.IsModified);
            Assert.AreEqual("one\r\n1½two\r\n", File.ReadAllText(path));
            if (!OperatingSystem.IsWindows())
            {
                Assert.AreEqual("notes.txt", new FileInfo(link).LinkTarget);
                Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.OtherWrite, File.GetUnixFileMode(path));
            }

            // Its own change is none of somebody else.
            Assert.IsFalse(await document.HasFileChangedAsync(TestContext.CancellationToken));
            document.Undo();
            Assert.IsTrue(document.IsModified);
            Assert.IsTrue(await document.SaveAsync(file, TestContext.CancellationToken));
            Assert.AreEqual("one\r\ntwo\r\n", File.ReadAllText(path));
        });
        Assert.HasCount(OperatingSystem.IsWindows() ? 1 : 2, Directory.GetFileSystemEntries(folder.Path), "Nothing else is left in the folder.");
    }

    [TestMethod]
    public async Task AFileThatSomebodyElseMakesMeanwhile_IsNotReplaced()
    {
        using var folder = new Folder();
        var path = Path.Combine(folder.Path, "new.txt");
        await Assert.ThrowsExactlyAsync<IOException>(async () => await new FileGrant(path).ReplaceAsync(async (stream, cancel) =>
        {
            await stream.WriteAsync("mine"u8.ToArray(), cancel);
            await File.WriteAllTextAsync(path, "theirs", cancel);
        }, TestContext.CancellationToken));
        Assert.AreEqual("theirs", await File.ReadAllTextAsync(path, TestContext.CancellationToken));
        Assert.HasCount(1, Directory.GetFiles(folder.Path));

        // From now on it is a file that is there.
        await new FileGrant(path).ReplaceAsync(async (stream, cancel) => await stream.WriteAsync("mine"u8.ToArray(), cancel), TestContext.CancellationToken);
        Assert.AreEqual("mine", await File.ReadAllTextAsync(path, TestContext.CancellationToken));
    }

    [TestMethod]
    public void Save_WritesNothing_WhenSomebodyElseHasChangedTheFile()
    {
        using var folder = new Folder();
        var path = folder.Write("notes.txt", "one");
        using var app = Create();
        RunAsync(app, async () =>
        {
            var file = new FileGrant(path);
            var document = TextDocument.Open(file, TestContext.CancellationToken);
            await document.Loading;
            Assert.IsFalse(await document.HasFileChangedAsync(TestContext.CancellationToken));
            document.Insert(0, "my ");
            File.WriteAllText(path, "another");
            Assert.IsTrue(await document.HasFileChangedAsync(TestContext.CancellationToken));
            Assert.IsFalse(await document.SaveAsync(file, TestContext.CancellationToken));
            Assert.IsTrue(document.IsModified);
            Assert.AreEqual("another", File.ReadAllText(path));

            Assert.IsTrue(await document.SaveAsync(file, replacesChanges: true, TestContext.CancellationToken));
            Assert.AreEqual("my one", File.ReadAllText(path));

            File.WriteAllText(path, "from outside");
            await document.ReloadAsync(TestContext.CancellationToken);
            Assert.AreEqual("from outside", document.ToString());
            Assert.IsFalse(document.IsModified);
            Assert.IsFalse(await document.HasFileChangedAsync(TestContext.CancellationToken));

            // A file that has gone is written again.
            File.Delete(path);
            Assert.IsTrue(await document.SaveAsync(file, TestContext.CancellationToken));
            Assert.AreEqual("from outside", File.ReadAllText(path));
        });
    }

    /// <summary>Nobody can write into the text that goes away, and lose it.</summary>
    [TestMethod]
    public void Reload_LetsNobodyWrite_UntilTheNewTextIsThere()
    {
        using var app = Create();
        using var gate = new SemaphoreSlim(1);
        RunAsync(app, async () =>
        {
            var document = TextDocument.Open(new GivenFile(() => new SlowStream("one"u8.ToArray(), gate)), TestContext.CancellationToken);
            await document.Loading;
            document.Insert(3, "!");
            using var cancel = new CancellationTokenSource();
            var reload = document.ReloadAsync(cancel.Token);
            Assert.IsTrue(document.IsLoading);
            Assert.IsFalse(document.CanUndo);
            Assert.ThrowsExactly<InvalidOperationException>(() => document.Insert(0, "lost "));
            Assert.ThrowsExactly<InvalidOperationException>(() => document.Undo());
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => document.ReloadAsync(TestContext.CancellationToken));

            // It ends without a new text, so all is as before.
            await cancel.CancelAsync();
            await Assert.ThrowsAsync<OperationCanceledException>(() => reload);
            Assert.IsFalse(document.IsLoading);
            document.Insert(0, "> ");
            Assert.AreEqual("> one!", document.ToString());
            Assert.IsTrue(document.CanUndo);

            gate.Release();
            await document.ReloadAsync(TestContext.CancellationToken);
            Assert.AreEqual("one", document.ToString());
            Assert.IsFalse(document.IsLoading || document.CanUndo || document.IsModified);
        });
    }

    /// <summary>The file of the document is another one when the save before has ended.</summary>
    [TestMethod]
    public void Reload_ReadsTheFileThatWasSavedLast()
    {
        using var app = Create();
        using var gate = new SemaphoreSlim(0);
        RunAsync(app, async () =>
        {
            var first = new KeptFile("first");
            var second = new KeptFile("") { BeforeReplacement = () => gate.WaitAsync() };
            var document = TextDocument.Open(first, TestContext.CancellationToken);
            await document.Loading;
            document.Insert(0, "not ");
            var save = document.SaveAsync(second, TestContext.CancellationToken);
            var reload = document.ReloadAsync(TestContext.CancellationToken);
            gate.Release();
            Assert.IsTrue(await save);
            await reload;
            Assert.AreSame(second, document.File);
            Assert.AreEqual("not first", document.ToString());
            Assert.IsFalse(document.IsModified);
        });
    }

    [TestMethod]
    public void Reload_KeepsTheEncodingThatTheAppHasNamed()
    {
        using var app = Create();
        RunAsync(app, async () =>
        {
            // Without a mark, nobody can see what it is.
            var file = new KeptFile("abc") { Bytes = Encoding.Unicode.GetBytes("abc") };
            var document = TextDocument.Open(file, TextEncoding.Utf16, TestContext.CancellationToken);
            await document.Loading;
            await document.ReloadAsync(TestContext.CancellationToken);
            Assert.AreEqual("abc", document.ToString());

            // It is another one after it was saved so.
            document.Format = document.Format with { Encoding = TextEncoding.Utf8 };
            Assert.IsTrue(await document.SaveAsync(file, TestContext.CancellationToken));
            await document.ReloadAsync(TestContext.CancellationToken);
            Assert.AreEqual("abc", document.ToString());
        });
    }

    /// <summary>Somebody else writes while the new file is made, which can take a while.</summary>
    [TestMethod]
    public void Save_WritesNothing_WhenTheFileChangesMeanwhile()
    {
        using var app = Create();
        RunAsync(app, async () =>
        {
            var file = new KeptFile("one");
            var document = TextDocument.Open(file, TestContext.CancellationToken);
            await document.Loading;
            document.Insert(0, "my ");
            file.WhileWriting = () => file.Bytes = "another"u8.ToArray();
            Assert.IsFalse(await document.SaveAsync(file, TestContext.CancellationToken));
            Assert.AreEqual("another", s_utf8.GetString(file.Bytes));
            Assert.IsTrue(document.IsModified);

            Assert.IsTrue(await document.SaveAsync(file, replacesChanges: true, TestContext.CancellationToken));
            Assert.AreEqual("my one", s_utf8.GetString(file.Bytes));
        });
    }

    [TestMethod]
    public void Undo_ComesBackToTheSavedText_WhenSomebodyTypesMeanwhile()
    {
        using var app = Create();
        using var gate = new SemaphoreSlim(0);
        RunAsync(app, async () =>
        {
            var document = new TextDocument();
            Type(document, 0, "a");
            var save = document.SaveAsync(new KeptFile("") { BeforeReplacement = () => gate.WaitAsync() }, TestContext.CancellationToken);
            Type(document, 1, "b");
            gate.Release();
            Assert.IsTrue(await save);
            Assert.IsTrue(document.IsModified);
            document.Undo();
            Assert.AreEqual("a", document.ToString());
            Assert.IsFalse(document.IsModified);
        });

        static void Type(TextDocument document, int place, string letter)
        {
            document.BeginStep(EditKind.Typing, TimeSpan.Zero, default, [new TextRange(place, place)], 1);
            document.Insert(place, letter);
            document.EndStep(default);
        }
    }

    /// <summary>A text that is only there in part cannot be written over the file, also when nobody could take the new one.</summary>
    [TestMethod]
    public void AReloadThatFails_LeavesTheDocumentReadOnly()
    {
        using var app = Create();
        RunAsync(app, async () =>
        {
            var document = TextDocument.Open(new GivenFile(() => new SlowStream(new byte[200_000].Select(static _ => (byte)'a').ToArray(), failsAt: 100_000)), TestContext.CancellationToken);
            await Assert.ThrowsExactlyAsync<IOException>(() => document.Loading);
            await Assert.ThrowsExactlyAsync<IOException>(() => document.ReloadAsync(TestContext.CancellationToken));
            Assert.IsTrue(document.IsReadOnly);

            var readable = new KeptFile("one");
            document = TextDocument.Open(readable, TestContext.CancellationToken);
            await document.Loading;
            using (document.BeginStep())
            {
                await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => document.ReloadAsync(TestContext.CancellationToken));
            }

            Assert.AreEqual("one", document.ToString());
        });
    }

    [TestMethod]
    public void MarkSaved_OnAnotherThread_Throws()
    {
        using var app = Create();
        RunAsync(app, async () =>
        {
            var document = new TextDocument("abc");
            var content = new TextContent(document.CurrentSnapshot, document.Format);

            // It belongs to this thread as soon as something here follows it.
            var isModified = new Computed<bool>(() => document.IsModified && document.LineCount > 0);
            Assert.IsFalse(isModified.Value);
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Task.Run(() => document.MarkSaved(content)));
        });
    }

    /// <summary>Where nothing can be made beside the file, the old bytes are there again when the disk is full.</summary>
    [TestMethod]
    [DataRow("a longer text than before")]
    [DataRow("short")]
    public async Task WritingInPlace_GivesTheOldBytesBack_WhenItFails(string text)
    {
        var old = "the text before"u8.ToArray();
        for (var failsAfter = 0; failsAfter <= text.Length; failsAfter++)
        {
            var file = new FullStream(failsAfter);
            file.Write(old);
            file.IsLimited = true;
            var content = new MemoryStream();
            content.Write(s_utf8.GetBytes(text));
            if (failsAfter == text.Length)
            {
                await FileReplacement.OverwriteAsync(file, content);
                Assert.AreEqual(text, s_utf8.GetString(file.ToArray()));
            }
            else
            {
                await Assert.ThrowsExactlyAsync<IOException>(() => FileReplacement.OverwriteAsync(file, content));
                Assert.AreEqual("the text before", s_utf8.GetString(file.ToArray()));
            }
        }
    }

    [TestMethod]
    public void AFailedSave_LosesNothing()
    {
        using var folder = new Folder();
        var path = folder.Write("notes.txt", "one");
        using var app = Create();
        RunAsync(app, async () =>
        {
            var file = new FileGrant(path);
            var document = TextDocument.Open(file, TestContext.CancellationToken);
            await document.Loading;
            document.Insert(0, new string('a', 100_000) + "€");
            document.Format = document.Format with { Encoding = TextEncoding.Latin1 };
            await Assert.ThrowsExactlyAsync<InvalidDataException>(() => document.SaveAsync(file, TestContext.CancellationToken));
            Assert.IsTrue(document.IsModified);
            Assert.AreEqual("one", File.ReadAllText(path));
            Assert.HasCount(1, Directory.GetFileSystemEntries(folder.Path));

            // A file that must not be written stays, although the folder would let us replace it.
            document.Format = default;
            File.SetAttributes(path, FileAttributes.ReadOnly);
            await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() => document.SaveAsync(file, TestContext.CancellationToken));
            File.SetAttributes(path, FileAttributes.Normal);
            Assert.AreEqual("one", File.ReadAllText(path));

            // Two at once: the later text is the one that stays.
            var first = document.SaveAsync(file, TestContext.CancellationToken);
            document.Replace(0, document.Length, "last");
            var second = document.SaveAsync(file, TestContext.CancellationToken);
            Assert.IsTrue(document.IsModified);
            Assert.IsTrue(await first);
            Assert.IsTrue(await second);
            Assert.IsFalse(document.IsModified);
            Assert.AreEqual("last", File.ReadAllText(path));
        });
    }

    [TestMethod]
    public void AFolderThatIsLocked_StillLetsItsFilesBeSaved()
    {
        if (OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess)
        {
            Assert.Inconclusive("It needs a folder without the right to write.");
            return;
        }

        using var folder = new Folder();
        var path = folder.Write("notes.txt", "one, which is longer");
        File.SetUnixFileMode(folder.Path, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            using var app = Create();
            RunAsync(app, async () =>
            {
                var document = new TextDocument("two");
                Assert.IsTrue(await document.SaveAsync(new FileGrant(path), TestContext.CancellationToken));
                Assert.AreEqual("two", File.ReadAllText(path));
            });
        }
        finally
        {
            File.SetUnixFileMode(folder.Path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    private static TestApplication Create() => new(static () => new Window("Test") { Content = new TextBlock("Text") });

    private static void RunAsync(TestApplication app, Func<Task> action)
    {
        var task = Task.CompletedTask;
        app.Run(() => task = action());
        app.WaitUntil(() => task.IsCompleted);
        task.GetAwaiter().GetResult();
    }

    private sealed class Folder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("xaui").FullName;

        public string Write(string name, string text)
        {
            var path = System.IO.Path.Combine(Path, name);
            File.WriteAllText(path, text);
            return path;
        }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }

    private sealed class GivenFile(Func<Stream> open) : FileGrant("notes.txt", path: null)
    {
        public override ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default) => new(open());

        public override ValueTask<FileStamp?> GetStampAsync(CancellationToken cancellationToken = default) => new((FileStamp?)null);
    }

    /// <summary>A file in memory. Each writing gives it another stamp.</summary>
    private sealed class KeptFile(string text) : FileGrant("kept.txt", path: null)
    {
        private int _version;

        public byte[] Bytes
        {
            get;
            set => (field, _version) = (value, _version + 1);
        } = s_utf8.GetBytes(text);

        /// <summary>Gets or sets what somebody else does while the new content is made.</summary>
        public Action? WhileWriting { get; set; }

        public Func<Task>? BeforeReplacement { get; init; }

        public override ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default) => new(new MemoryStream(Bytes));

        public override ValueTask<FileStamp?> GetStampAsync(CancellationToken cancellationToken = default) => new(new FileStamp(Bytes.Length, DateTimeOffset.UnixEpoch.AddSeconds(_version)));

        public override async ValueTask ReplaceAsync(Func<Stream, CancellationToken, Task> write, CancellationToken cancellationToken = default)
        {
            WhileWriting?.Invoke();
            WhileWriting = null;
            var content = new MemoryStream();
            await write(content, cancellationToken);
            if (BeforeReplacement is { } wait)
            {
                await wait();
            }

            Bytes = content.ToArray();
        }
    }

    /// <summary>A file on a disk that gets full after some bytes, which stay written. Then it takes only what replaces others.</summary>
    private sealed class FullStream(int room) : MemoryStream
    {
        private int _room = room;

        public bool IsLimited { get; set; }

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!IsLimited)
            {
                Write(buffer.Span);
                return;
            }

            var count = Math.Min(_room, buffer.Length);
            Write(buffer.Span[..count]);
            _room -= count;
            if (count < buffer.Length)
            {
                IsLimited = false;
                throw new IOException("The disk is full.");
            }
        }
    }

    /// <summary>Gives a few bytes at a time. With a gate it waits before each block.</summary>
    private sealed class SlowStream(byte[] bytes, SemaphoreSlim? gate = null, int failsAt = int.MaxValue) : MemoryStream(bytes)
    {
        private long _next;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (gate is not null && Position >= _next)
            {
                await gate.WaitAsync(cancellationToken);
                _next += 65_536;
            }

            if (Position >= failsAt)
            {
                throw new IOException("The disk is gone.");
            }

            return Read(buffer.Span[..Math.Min(buffer.Length, 7_001)]);
        }
    }
}
