// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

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

/// <summary>A text that is open, in one tab or in one at each side. It has one history, so an undo at one side is one at the other.</summary>
public sealed class OpenText
{
    private readonly EditorSession _session;
    private readonly State<string?> _path;
    private readonly State<OutsideChange> _outside = new(OutsideChange.None);
    private readonly State<Indent> _indent;
    private readonly State<bool> _isSaving = new(false);
    private readonly string _newName;
    private bool _isChecking;

    internal OpenText(EditorSession session, string? path, string newName, TextDocument document)
    {
        (_session, _newName, Document) = (session, newName, document);
        _path = new State<string?>(path);
        _indent = new State<Indent>(new Indent(FileKind.Get(path ?? "").TabSize, HasTabs: false));
        FindIndent();
    }

    /// <summary>Gets the text.</summary>
    public TextDocument Document { get; }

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

    /// <summary>Gets whether it is written now.</summary>
    public bool IsSaving => _isSaving.Value;

    /// <summary>Gets whether the user has something that is not in the file.</summary>
    public bool IsChanged => Document.IsModified || Outside != OutsideChange.None;

    /// <summary>Writes the text into its file.</summary>
    /// <param name="replacesChanges">Whether it goes over what somebody else has written there.</param>
    /// <returns>Whether it was written. If not, <see cref="Outside"/> or a message says why.</returns>
    /// <exception cref="InvalidOperationException">It has no file yet.</exception>
    public Task<bool> SaveAsync(bool replacesChanges = false) => SaveAsync(Path ?? throw new InvalidOperationException("A new text needs a path."), replacesChanges);

    /// <summary>Writes the text into a file, which is the one of the text from then on.</summary>
    /// <param name="path">The path.</param>
    /// <param name="replacesChanges">Whether it goes over what is there.</param>
    /// <returns>Whether it was written.</returns>
    public async Task<bool> SaveAsync(string path, bool replacesChanges)
    {
        if (_isSaving.Peek() || Document.IsReadOnly)
        {
            return false;
        }

        _isSaving.Value = true;
        try
        {
            if (!await Document.SaveAsync(_session.Disk.GetFile(path), replacesChanges || _outside.Peek() == OutsideChange.Gone))
            {
                _outside.Value = OutsideChange.Changed;
                return false;
            }

            (_path.Value, _outside.Value) = (path, OutsideChange.None);
            return true;
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            _session.Say($"{System.IO.Path.GetFileName(path)} could not be saved. {exception.Message}");
            return false;
        }
        finally
        {
            _isSaving.Value = false;
        }
    }

    /// <summary>Takes the text of the file in the place of this one.</summary>
    public async Task ReloadAsync()
    {
        try
        {
            await Document.ReloadAsync();
            _outside.Value = OutsideChange.None;
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception) || exception is InvalidDataException)
        {
            _session.Say($"{Name} could not be read. {exception.Message}");
        }
    }

    /// <summary>Looks whether somebody else has changed the file. Without changes of the user the new text is taken.</summary>
    public async Task CheckAsync()
    {
        if (_isChecking || _isSaving.Peek() || _path.Peek() is not { } path || Document.IsReadOnly)
        {
            return;
        }

        _isChecking = true;
        try
        {
            if (!await Document.HasFileChangedAsync())
            {
                // Somebody can have brought it back.
                _outside.Value = OutsideChange.None;
            }
            else if (await DiskThread.Run(() => _session.Disk.Look(path)) is null)
            {
                _outside.Value = OutsideChange.Gone;
            }
            else if (Document.IsModified)
            {
                _outside.Value = OutsideChange.Changed;
            }
            else
            {
                await ReloadAsync();
            }
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            // A disk that does not answer now may do so later.
        }
        finally
        {
            _isChecking = false;
        }
    }

    /// <inheritdoc/>
    public override string ToString() => Name;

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
