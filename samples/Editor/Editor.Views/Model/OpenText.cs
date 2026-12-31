// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Text;

namespace Editor.Model;

/// <summary>What another program has done with a file that is open here.</summary>
public enum OutsideChange
{
    /// <summary>Nothing that the user has to know.</summary>
    None,

    /// <summary>It has another text, and the user has changed this one too.</summary>
    Changed,

    /// <summary>It is not there any more.</summary>
    Gone,
}

/// <summary>What the user knows of a text when they decide about its changes.</summary>
/// <param name="Version">The version of the text.</param>
/// <param name="Format">How it is written.</param>
/// <param name="Outside">What somebody else has done with the file.</param>
public readonly record struct TextState(long Version, TextFormat Format, OutsideChange Outside);

/// <summary>A text that is open, in one tab or in one at each side. It has one history, so an undo at one side is one at the other.</summary>
public sealed class OpenText
{
    private const int LongestKept = 4 * 1024 * 1024;

    private readonly EditorSession _session;
    private readonly State<string?> _path;
    private readonly State<OutsideChange> _outside = new(OutsideChange.None);
    private readonly State<Indent> _indent;
    private readonly State<int> _saves = new(0);
    private readonly State<FoundProblems> _problems = new(FoundProblems.None);
    private readonly string _newName;

    // One after the other: a file is read, written, looked at or renamed.
    private readonly SemaphoreSlim _alone = new(1);

    // The file that the changes belong to, when the text has come back after a start and the file is another one meanwhile.
    private FileStamp? _base;

    internal OpenText(EditorSession session, string? path, string newName, TextDocument document)
    {
        (_session, _newName, Document) = (session, newName, document);
        _path = new State<string?>(path);
        _indent = new State<Indent>(new Indent(FileKind.Get(path ?? "").TabSize, HasTabs: false));
        FindIndent();
    }

    /// <summary>Gets the text.</summary>
    public TextDocument Document { get; }

    /// <summary>Gets what each view of the text says: whether an input method shows a text in work there, which can hide what was selected.</summary>
    internal BindableList<Func<bool>> InputMethods { get; } = [];

    /// <summary>Gets whether an input method hides a part of the text, or could.</summary>
    internal bool IsInWork => InputMethods.Any(static isInWork => isInWork());

    /// <summary>Gets the path of its file, or <see langword="null"/> for a new text.</summary>
    public string? Path => _path.Value;

    /// <summary>Gets the name that the user reads.</summary>
    public string Name => Path is { } path ? System.IO.Path.GetFileName(path) : _newName;

    /// <summary>Gets its kind.</summary>
    public FileKind Kind => FileKind.Get(Path ?? "");

    /// <summary>Gets how its lines are indented.</summary>
    public Indent Indent
    {
        get => _indent.Value;
        set => _indent.Value = value;
    }

    /// <summary>Gets what somebody else has done with the file.</summary>
    public OutsideChange Outside => _outside.Value;

    /// <summary>Gets what is wrong in it, as far as its kind can be checked.</summary>
    public FoundProblems Problems
    {
        get => _problems.Value;
        internal set => _problems.Value = value;
    }

    /// <summary>Gets whether it is written now.</summary>
    public bool IsSaving => _saves.Value > 0;

    /// <summary>Gets whether the user has something that is not in the file.</summary>
    public bool IsChanged => Document.IsModified || Outside != OutsideChange.None;

    /// <summary>Gets what the user can decide about now. It is another one after each change.</summary>
    internal TextState State => new(Document.Version, Document.Format, Outside);

    /// <summary>Gets the file to which the changes belong. While <see cref="Outside"/> asks, it is the one of before.</summary>
    internal FileStamp? BaseStamp => _base ?? Document.Stamp;

    /// <summary>Gives all lines the same end, as one step.</summary>
    /// <param name="lineBreak">The end.</param>
    public void SetLineBreak(LineBreak lineBreak)
    {
        if (Document.IsReadOnly)
        {
            return;
        }

        using var step = Document.BeginStep();
        Document.Format = Document.Format with { LineBreak = lineBreak };
        var end = Document.Format.LineBreakText;
        for (var i = Document.LineCount - 2; i >= 0; i--)
        {
            // From the last one on, so the lines before it stay where they are.
            var place = Document.GetLine(i).End;
            var old = Document[place] == '\r' && place + 1 < Document.Length && Document[place + 1] == '\n' ? 2 : 1;
            if (old != end.Length || Document[place] != end[0])
            {
                Document.Replace(place, old, end);
            }
        }
    }

    /// <summary>Writes the text into its file.</summary>
    /// <param name="replacesChanges">Whether it goes over what somebody else has written there. Without it nothing is written until the user has chosen.</param>
    /// <returns>Whether it was written. If not, <see cref="Outside"/> or a message says why.</returns>
    /// <exception cref="InvalidOperationException">It has no file yet.</exception>
    public Task<bool> SaveAsync(bool replacesChanges = false) => Path is null ? throw new InvalidOperationException("A new text needs a path.") : SaveToAsync(null, replacesChanges);

    /// <summary>Writes the text into a file, which is the one of the text from then on.</summary>
    /// <param name="path">The path.</param>
    /// <param name="replacesChanges">Whether it goes over what is there.</param>
    /// <returns>Whether it was written.</returns>
    public Task<bool> SaveAsync(string path, bool replacesChanges) => SaveToAsync(path, replacesChanges);

    private async Task<bool> SaveToAsync(string? other, bool replacesChanges)
    {
        if (Document.IsReadOnly)
        {
            return false;
        }

        _saves.Value++;
        await _alone.WaitAsync();

        // The file can have got another name while this one has waited.
        var path = other ?? _path.Peek()!;
        try
        {
            var isWritten = await WriteAsync(path, replacesChanges);
            if (!isWritten && path == _path.Peek() && _outside.Peek() == OutsideChange.Changed)
            {
                // The question stands above the text. Who only presses the keys has to hear that they did nothing.
                _session.Say($"{Name} is not saved. Choose first which text stays.");
            }

            return isWritten;
        }
        catch (InvalidDataException exception)
        {
            _session.Say($"{System.IO.Path.GetFileName(path)} is not saved. {exception.Message}", "Save as UTF-8", () =>
            {
                Document.Format = Document.Format with { Encoding = TextEncoding.Utf8, HasByteOrderMark = false };
                _ = SaveToAsync(other, replacesChanges);
            });
            return false;
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            _session.Say($"{System.IO.Path.GetFileName(path)} is not saved. {exception.Message}");
            return false;
        }
        finally
        {
            _alone.Release();
            _saves.Value--;
        }
    }

    /// <summary>Writes the text into its file for somebody who tells the user about many files at once, and who has the text alone, see <see cref="RunAloneAsync{T}"/>.</summary>
    /// <returns>Whether it was written. If not, another program has changed the file.</returns>
    /// <exception cref="IOException">The file cannot be written, or is not there any more.</exception>
    /// <exception cref="InvalidDataException">The encoding does not have a character of the text.</exception>
    internal async Task<bool> WriteAsync()
    {
        _saves.Value++;
        try
        {
            return await WriteAsync(Path!, replacesChanges: false, isThere: true);
        }
        finally
        {
            _saves.Value--;
        }
    }

    /// <summary>Takes the text of the file in the place of this one. Undo gives this one back.</summary>
    public async Task ReloadAsync()
    {
        await _alone.WaitAsync();
        try
        {
            if (!Document.IsLoading && _path.Peek() is not null)
            {
                await ReadAsync();
            }
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception) || exception is InvalidDataException)
        {
            _session.Say($"{Name} cannot be read. {exception.Message}");
        }
        finally
        {
            _alone.Release();
        }
    }

    /// <summary>Looks whether somebody else has changed the file. Without changes of the user the new text is taken.</summary>
    public async Task CheckAsync()
    {
        // Who writes or reads now sees the change too.
        if (_alone.CurrentCount == 0 || _path.Peek() is not { } path || Document.IsReadOnly)
        {
            return;
        }

        await _alone.WaitAsync();
        try
        {
            if (await DiskThread.Run(() => _session.Disk.Look(path)) is null)
            {
                _outside.Value = OutsideChange.Gone;
            }
            else if (Document.File is null)
            {
                // The file was gone when the text came back after a start.
                _outside.Value = OutsideChange.Changed;
            }
            else if (!await Document.HasFileChangedAsync())
            {
                // Somebody can have brought it back. A question from before the last start stays, as long as there is something to ask about. An undo to the text of the file has answered it.
                _base = Document.IsModified ? _base : null;
                _outside.Value = _base is not null ? OutsideChange.Changed : OutsideChange.None;
            }
            else if (Document.IsModified)
            {
                _outside.Value = OutsideChange.Changed;
            }
            else
            {
                await ReadAsync();
            }
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception) || exception is InvalidDataException)
        {
            // A disk that does not answer now may do so later, and what is no text now is seen when it is opened.
        }
        finally
        {
            _alone.Release();
        }
    }

    /// <summary>Puts a text over the one of the file, as one step. It was kept when the app ended.</summary>
    /// <param name="kept">The text.</param>
    internal void Restore(KeptText kept)
    {
        // When the app has ended just after a save, both are the same.
        if (kept.Text.ToString() is var text && text != Document.CurrentSnapshot.ToString())
        {
            Document.Replace(0, Document.Length, text);
        }

        Document.Format = kept.Format;
        if (Path is null)
        {
            return;
        }

        if (Document.File is null)
        {
            _outside.Value = OutsideChange.Gone;
        }
        else if (Document.IsModified && kept.Stamp != Document.Stamp)
        {
            (_base, _outside.Value) = (kept.Stamp ?? default(FileStamp), OutsideChange.Changed);
        }
    }

    /// <summary>Does something with the file while nobody reads or writes it, such as giving it another name.</summary>
    /// <param name="action">What it does.</param>
    internal async Task<T> RunAloneAsync<T>(Func<Task<T>> action)
    {
        await _alone.WaitAsync();
        try
        {
            return await action();
        }
        finally
        {
            _alone.Release();
        }
    }

    /// <summary>Waits until all that was asked of the file is done. Only then somebody knows whether the text has changes.</summary>
    internal Task WaitAsync() => IsSaving ? RunAloneAsync(static () => Task.FromResult(true)) : Task.CompletedTask;

    /// <summary>The app has given the file another name.</summary>
    /// <param name="path">The new path.</param>
    internal void MoveTo(string path)
    {
        if (Document.File is not null)
        {
            Document.MoveTo(_session.Disk.GetFile(path));
        }

        _path.Value = path;
    }

    /// <inheritdoc/>
    public override string ToString() => Name;

    /// <param name="path">The path.</param>
    /// <param name="replacesChanges">Whether it goes over what is there.</param>
    /// <param name="isThere">Whether the file has to be there. Otherwise one that is gone is made again.</param>
    private async Task<bool> WriteAsync(string path, bool replacesChanges, bool isThere = false)
    {
        var own = _path.Peek();
        if (path != own && await FindOpenAsync(path) is { } open)
        {
            if (open != this)
            {
                _session.Say($"{System.IO.Path.GetFileName(path)} is open here, with a text of its own. Close it first.");
                return false;
            }

            path = own!;
        }

        var isOwn = path == own;
        if (isOwn && !replacesChanges && _outside.Peek() == OutsideChange.Changed)
        {
            return false;
        }

        // The document asks only about the file that it has read. Where it knows of none, nothing may be there.
        var isNew = !replacesChanges && (!isOwn || Document.File is null || _outside.Peek() == OutsideChange.Gone);
        var file = _session.Disk.GetFile(path);
        var guarded = isNew || isThere ? new GuardedFile(file, isThere) : null;
        try
        {
            if (!await Document.SaveAsync(guarded ?? file, replacesChanges))
            {
                _outside.Value = OutsideChange.Changed;
                return false;
            }
        }
        catch (IOException) when (isNew && guarded!.HasRefused)
        {
            if (isOwn)
            {
                _outside.Value = OutsideChange.Changed;
            }
            else
            {
                _session.Say($"{System.IO.Path.GetFileName(path)} is there already.");
            }

            return false;
        }

        if (guarded is not null)
        {
            // Only this one time.
            Document.MoveTo(file);
        }

        (_path.Value, _outside.Value, _base) = (path, OutsideChange.None, null);
        return true;
    }

    /// <summary>Finds the open text of a file. Most disks of macOS and Windows take <c>A.txt</c> and <c>a.txt</c> for the same name.</summary>
    private async Task<OpenText?> FindOpenAsync(string path)
    {
        if (_session.Find(path) is { } open)
        {
            return open;
        }

        foreach (var text in _session.Texts.ToArray())
        {
            if (text._path.Peek() is { } other && string.Compare(other, path, CultureInfo.InvariantCulture, CompareOptions.IgnoreCase) == 0
                && await _session.Disk.GetFile(other).GetStampAsync() is { } stamp && stamp == await _session.Disk.GetFile(path).GetStampAsync())
            {
                return text;
            }
        }

        return null;
    }

    private async Task ReadAsync()
    {
        // The text of before stays in memory for undo. For a long log that grows all the time that would be too much.
        await Document.ReloadAsync(_session.Disk.GetFile(_path.Peek()!), keepsSteps: Document.IsModified || Document.Length < LongestKept);
        (_outside.Value, _base) = (OutsideChange.None, null);
    }

    // Like a handler of an event: nobody waits for the end.
    private async void FindIndent()
    {
        try
        {
            await Document.Loading;
        }
        catch (Exception)
        {
            // The view says why it cannot be read.
            return;
        }

        _indent.Value = Indent.Find(Document.CurrentSnapshot, _indent.Peek());
    }
}
