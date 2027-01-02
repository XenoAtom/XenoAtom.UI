// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What a document does with its file, whatever others do with it meanwhile.</summary>
[TestClass]
public sealed class DocumentSaveTests
{
    public TestContext TestContext { get; set; } = null!;

    /// <summary>A folder can be a link, a file can have two names, and on some systems the letters of a name can be large or small.</summary>
    [TestMethod]
    [DataRow("link")]
    [DataRow("linked folder")]
    [DataRow("letters")]
    public void Save_ThroughAnotherPath_LosesNothingOfOthers(string way)
    {
        var folder = Directory.CreateTempSubdirectory("documents").FullName;
        try
        {
            var path = Path.Combine(folder, "inside", "notes.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "one");
            var other = way switch
            {
                "link" => Path.Combine(folder, "link.txt"),
                "linked folder" => Path.Combine(folder, "folder", "notes.txt"),
                _ => Path.Combine(folder, "inside", "NOTES.txt"),
            };
            try
            {
                _ = way switch
                {
                    "link" => File.CreateSymbolicLink(other, path),
                    "linked folder" => Directory.CreateSymbolicLink(Path.Combine(folder, "folder"), Path.Combine(folder, "inside")),
                    _ => null as FileSystemInfo,
                };
            }
            catch (IOException) when (OperatingSystem.IsWindows())
            {
                Assert.Inconclusive("This user cannot make a link.");
            }

            if (!File.Exists(other))
            {
                Assert.Inconclusive("Here these are two files.");
            }

            RunAsync(async () =>
            {
                var document = TextDocument.Open(new FileGrant(path), TestContext.CancellationToken);
                await document.Loading;
                document.Insert(0, "my ");
                Assert.IsTrue(await document.SaveAsync(new FileGrant(other), TestContext.CancellationToken), "Nobody else has changed it.");
                Assert.AreEqual("my one", File.ReadAllText(path));

                File.WriteAllText(path, "from somebody else");
                document.Insert(0, "again ");
                Assert.IsFalse(await document.SaveAsync(new FileGrant(path), TestContext.CancellationToken));
                Assert.AreEqual("from somebody else", File.ReadAllText(path));
                Assert.IsTrue(await document.SaveAsync(new FileGrant(other), replacesChanges: true, TestContext.CancellationToken));
                Assert.AreEqual("again my one", File.ReadAllText(path));
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void Save_IntoAnotherFile_DoesNotAsk()
    {
        var folder = Directory.CreateTempSubdirectory("documents").FullName;
        try
        {
            var (path, other) = (Path.Combine(folder, "a.txt"), Path.Combine(folder, "b.txt"));
            File.WriteAllText(path, "one");
            File.WriteAllText(other, "another file");
            RunAsync(async () =>
            {
                var document = TextDocument.Open(new FileGrant(path), TestContext.CancellationToken);
                await document.Loading;
                Assert.IsTrue(await document.SaveAsync(new FileGrant(other), TestContext.CancellationToken));
                Assert.AreEqual("one", File.ReadAllText(other));
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void MarkSaved_TakesTheFormatThatWasWritten()
    {
        var document = new TextDocument("one");
        var written = new TextContent(document.CurrentSnapshot, document.Format);
        document.Format = document.Format with { Encoding = TextEncoding.Utf16 };
        document.MarkSaved(written);
        Assert.IsTrue(document.IsModified, "The file has the old encoding.");
        document.Format = written.Format;
        Assert.IsFalse(document.IsModified);
    }

    [TestMethod]
    public void Loading_IsTheReadingOfNow()
    {
        var path = Path.Combine(Path.GetTempPath(), $"loading-{Guid.NewGuid():N}.txt");
        try
        {
            RunAsync(async () =>
            {
                // A disk that answers at once would end the reading before the test has looked at it.
                var file = new HeldFile(path);
                var document = TextDocument.Open(file, TestContext.CancellationToken);
                file.CanOpen.Release();
                await Assert.ThrowsExactlyAsync<FileNotFoundException>(() => document.Loading);
                File.WriteAllText(path, "one");
                var reload = document.ReloadAsync(TestContext.CancellationToken);
                Assert.IsTrue(document.IsLoading);
                file.CanOpen.Release();
                await document.Loading;
                Assert.IsFalse(document.IsLoading);
                Assert.AreEqual("one", document.ToString());
                await reload;

                // The text stays as it was, and it is a whole one.
                File.Delete(path);
                reload = document.ReloadAsync(TestContext.CancellationToken);
                var loading = document.Loading;
                file.CanOpen.Release();
                await Assert.ThrowsExactlyAsync<FileNotFoundException>(() => reload);
                await Assert.ThrowsExactlyAsync<FileNotFoundException>(() => loading);
                Assert.IsNull(document.LoadError);
                await document.Loading;
            });
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>A file that can be opened as often as the test allows it.</summary>
    private sealed class HeldFile(string path) : FileGrant(path)
    {
        public SemaphoreSlim CanOpen { get; } = new(0);

        public override async ValueTask<Stream> OpenReadAsync(CancellationToken cancellationToken = default)
        {
            await CanOpen.WaitAsync(cancellationToken);
            return await base.OpenReadAsync(cancellationToken);
        }
    }

    private static void RunAsync(Func<Task> action)
    {
        using var app = new TestApplication(() => new Window("Test"));
        Task task = null!;
        app.Run(() => task = action());

        // Each step needs a thread of the pool, and the other tests can have all of them for some seconds.
        app.WaitUntil(() => task.IsCompleted, TimeSpan.FromSeconds(60));
        task.GetAwaiter().GetResult();
    }
}
