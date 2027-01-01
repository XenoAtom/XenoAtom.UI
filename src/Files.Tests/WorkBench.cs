// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Text;
using Files.Model;
using Files.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;

namespace Files.Tests;

/// <summary>A disk for the tests of what changes files, without an app: one that is only played, or a folder that the test has made on this computer.</summary>
internal sealed class WorkBench : IFileQuestions, IDisposable
{
    private readonly TempFolder? _temp;

    private WorkBench(IFileSource source, string root, TempFolder? temp) => (Source, Root, _temp) = (source, root, temp);

    public IFileSource Source { get; }

    public PracticeFiles Disk => (PracticeFiles)Source;

    /// <summary>Gets the path of the folder with all files of the test.</summary>
    public string Root { get; }

    /// <summary>Gets or sets the answer to a question about two files with the same name. Without one, a question fails the test.</summary>
    public Func<FileConflict, ConflictAnswer>? OnConflict { get; set; }

    /// <summary>Gets or sets the answer to the question whether something may be deleted for good.</summary>
    public Func<IReadOnlyList<string>, bool>? OnDelete { get; set; }

    /// <summary>Gets or sets the answer to the question for another name. It gets the one that is possible.</summary>
    public Func<string, string?>? OnName { get; set; }

    /// <summary>Gets or sets whether the test has written something as another program.</summary>
    public bool HasWritten { get; set; }

    /// <summary>Gets or sets what was there before.</summary>
    public string? Overwritten { get; set; }

    public CancellationTokenSource Cancel { get; private set; } = new();

    public static WorkBench Create(bool isReal)
    {
        if (!isReal)
        {
            return new WorkBench(new PracticeFiles(TimeProvider.System), PracticeFiles.Root, temp: null);
        }

        var temp = new TempFolder();
        var root = temp.Get("disk");
        Directory.CreateDirectory(root);
        return new WorkBench(new ComputerFiles(new FolderOfTrash(temp), root), root, temp);
    }

    /// <summary>Gets the full path of <c>a/b</c>.</summary>
    public string Get(string path) => Path.Join(Root, path.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Creates files as another program would: <c>a/b=text</c> is a file, <c>a/</c> a folder and <c>a->b</c> a link.</summary>
    public WorkBench With(params ReadOnlySpan<string> files)
    {
        foreach (var file in files)
        {
            if (file.EndsWith('/'))
            {
                CreateFolder(Get(file[..^1]));
            }
            else if (file.Split("->") is [var link, var target])
            {
                CreateFolder(Path.GetDirectoryName(Get(link))!);
                if (Source is PracticeFiles disk)
                {
                    disk.AddLink(Get(link), Get(target));
                }
                else if (Directory.Exists(Get(target)))
                {
                    // On Windows a link to a folder must be a directory link.
                    Directory.CreateSymbolicLink(Get(link), Get(target));
                }
                else
                {
                    File.CreateSymbolicLink(Get(link), Get(target));
                }
            }
            else
            {
                var (path, text) = file.Split('=') is [var name, var content] ? (name, content) : throw new ArgumentException(file);
                CreateFolder(Path.GetDirectoryName(Get(path))!);
                if (Source is PracticeFiles disk)
                {
                    disk.Write(Get(path), text);
                }
                else
                {
                    File.WriteAllText(Get(path), text);
                }
            }
        }

        return this;
    }

    /// <summary>Gets all that is there, as in <see cref="With"/>, in the order of the paths.</summary>
    public string[] GetAll(string folder = "")
    {
        var found = new List<string>();
        Add(folder.Length == 0 ? Root : Get(folder), "");
        found.Sort(StringComparer.Ordinal);
        return [.. found];

        void Add(string path, string way)
        {
            var isEmpty = true;
            foreach (var entry in Source.Read(path, new EntryTable(path)).ToArray())
            {
                isEmpty = false;
                switch (entry.Kind)
                {
                    case FileKind.Folder:
                        Add(entry.Path, $"{way}{entry.Name}/");
                        break;
                    case FileKind.File:
                        using (var reader = new StreamReader(Source.OpenRead(entry.Path), Encoding.UTF8))
                        {
                            found.Add($"{way}{entry.Name}={reader.ReadToEnd()}");
                        }

                        break;
                    default:
                        found.Add($"{way}{entry.Name}->");
                        break;
                }
            }

            if (isEmpty && way.Length > 0)
            {
                found.Add(way);
            }
        }
    }

    public string? TryRead(string path)
    {
        if (Source.Look(Get(path)) is not { Kind: FileKind.File })
        {
            return null;
        }

        using var reader = new StreamReader(Source.OpenRead(Get(path)), Encoding.UTF8);
        return reader.ReadToEnd();
    }

    public void AssertAll(params string[] expected) => Assert.AreEqual(string.Join('\n', expected.Order(StringComparer.Ordinal)), string.Join('\n', GetAll()));

    /// <summary>Runs something, and expects no error.</summary>
    public WorkRun Do(Action<WorkRun> work)
    {
        var (run, error) = Try(work);
        return error is null ? run : throw new AssertFailedException($"{error.GetType().Name}: {error.Message}", error);
    }

    /// <summary>Runs something, and expects an error for the user.</summary>
    public WorkRun Fail(Action<WorkRun> work, string part)
    {
        var (run, error) = Try(work);
        Assert.IsTrue(error is not null && DiskThread.IsFromDisk(error), $"{error}");
        StringAssert.Contains(error!.Message, part);
        return run;
    }

    public (WorkRun Run, Exception? Error) Try(Action<WorkRun> work)
    {
        var run = new WorkRun(Source, this, static (_, _) => { }, Cancel.Token);
        try
        {
            work(run);
            return (run, null);
        }
        catch (Exception exception) when (exception is not UnitTestAssertException)
        {
            return (run, exception);
        }
    }

    public WorkRun Copy(string paths, string folder) => Do(CreateTransfer(paths, folder, isMove: false).Run);

    public WorkRun Move(string paths, string folder) => Do(CreateTransfer(paths, folder, isMove: true).Run);

    public WorkRun Delete(string paths) => Do(new FileRemoval(Split(paths)).Run);

    public WorkRun Rename(string path, string name) => Do(run => FileSteps.Rename(run, Get(path), name));

    public WorkRun Undo(WorkRun last)
    {
        Cancel = new CancellationTokenSource();
        return Do(new UndoEntry("It", last.Steps).Run);
    }

    /// <summary>Creates a transfer of several files, which have a space between them.</summary>
    public FileTransfer CreateTransfer(string paths, string folder, bool isMove) => new(Split(paths), folder.Length == 0 ? Root : Get(folder), isMove);

    public ConflictAnswer AskConflict(FileConflict conflict, CancellationToken cancellationToken)
    {
        var answer = OnConflict?.Invoke(conflict) ?? throw new AssertFailedException($"Nobody expects a question about {conflict}.");
        cancellationToken.ThrowIfCancellationRequested();
        return answer;
    }

    public bool AskDelete(IReadOnlyList<string> paths, string reason, bool isReplaced, CancellationToken cancellationToken)
        => OnDelete?.Invoke(paths) ?? throw new AssertFailedException($"Nobody expects a question about {string.Join(", ", paths)}: {reason}");

    public string? AskName(string name, string folder, string possible, CancellationToken cancellationToken)
        => OnName is { } answer ? answer(possible) : throw new AssertFailedException($"Nobody expects a question about {name}.");

    public void Dispose()
    {
        Cancel.Dispose();
        _temp?.Dispose();
    }

    private string[] Split(string paths) => [.. paths.Split(' ').Select(Get)];

    private void CreateFolder(string path)
    {
        if (Source is PracticeFiles disk)
        {
            disk.AddFolder(path);
        }
        else
        {
            Directory.CreateDirectory(path);
        }
    }
}

/// <summary>A folder beside the files of a test that stands for the trash of the system.</summary>
internal sealed class FolderOfTrash(TempFolder temp) : IPlatformTrash
{
    private int _count;

    public ValueTask<ImmutableArray<TrashResult>> MoveAsync(FileList files, CancellationToken cancellationToken = default)
    {
        var results = ImmutableArray.CreateBuilder<TrashResult>();
        foreach (var file in files)
        {
            // Nothing outside of the folder of the test is ever moved.
            Assert.StartsWith(temp.Path, file.Path!);
            var place = temp.Get($"trash/{++_count}/{file.Name}");
            Directory.CreateDirectory(Path.GetDirectoryName(place)!);
            NativeFiles.Rename(file.Path!, place);
            results.Add(new TrashResult(file, null) { Place = place });
        }

        return new ValueTask<ImmutableArray<TrashResult>>(results.ToImmutable());
    }

    public ValueTask RestoreAsync(TrashResult moved, CancellationToken cancellationToken = default)
    {
        NativeFiles.Rename(moved.Place!, moved.File.Path!);
        return default;
    }
}
