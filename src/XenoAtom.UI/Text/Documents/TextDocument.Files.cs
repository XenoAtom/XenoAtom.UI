// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Text;

public sealed partial class TextDocument
{
    private bool _isLoading;
    private Exception? _loadError;
    private double? _loadProgress;
    private Task _saving = Task.CompletedTask;

    // The file as it was when it was read or written.
    private FileStamp? _stamp;

    /// <summary>Gets the file that was opened or saved last, or <see langword="null"/>.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public FileGrant? File
    {
        get
        {
            _ = _infoVersion.Value;
            return field;
        }
        private set;
    }

    /// <summary>Gets whether the file is still read. What is there can be shown, searched and copied, and <see cref="Replace"/> throws.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public bool IsLoading => _infoVersion.Value >= 0 && _isLoading;

    /// <summary>Gets how much of the file is read, from 0 to 1, or <see langword="null"/> when it is not known, or when nothing is read.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public double? LoadProgress => _infoVersion.Value >= 0 ? _loadProgress : null;

    /// <summary>Gets why the file could not be read to its end, or <see langword="null"/>. Then the text cannot be changed: the file would lose what is missing here.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public Exception? LoadError => _infoVersion.Value >= 0 ? _loadError : null;

    /// <summary>Gets whether <see cref="Replace"/> throws, because the file is still read, or could not be read.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public bool IsReadOnly => IsLoading || LoadError is not null;

    /// <summary>Gets a task that ends when the file is read. It fails with <see cref="LoadError"/>.</summary>
    public Task Loading { get; private set; } = Task.CompletedTask;

    /// <summary>Opens a file and finds out how it is written. The document is there at once, and its text comes from the start on, while other things go on.</summary>
    /// <param name="file">The file.</param>
    /// <param name="cancellationToken">Ends the reading. What has come stays, and <see cref="LoadError"/> says why.</param>
    /// <returns>The document. See <see cref="Loading"/>.</returns>
    /// <inheritdoc cref="Open(FileGrant, TextEncoding?, CancellationToken)" path="/exception"/>
    public static TextDocument Open(FileGrant file, CancellationToken cancellationToken = default) => Open(file, encoding: null, cancellationToken);

    /// <summary>Opens a file. The document is there at once, and its text comes from the start on, while other things go on.</summary>
    /// <param name="file">The file.</param>
    /// <param name="encoding">How it is written, or <see langword="null"/> to find it out.</param>
    /// <param name="cancellationToken">Ends the reading. What has come stays, and <see cref="LoadError"/> says why.</param>
    /// <returns>The document. See <see cref="Loading"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">No application runs on this thread. <see cref="TextContent.ReadAsync(Stream, CancellationToken)"/> needs none.</exception>
    public static TextDocument Open(FileGrant file, TextEncoding? encoding, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        var dispatcher = Dispatcher.Current;
        if (!dispatcher.IsRunning)
        {
            throw new InvalidOperationException("A document gets the text of its file on the thread of an application, and none runs here.");
        }

        var document = new TextDocument { File = file, _isLoading = true };
        var loader = new Loader(document, dispatcher, file, encoding, cancellationToken);
        document.Loading = loader.Task;
        loader.Start();
        return document;
    }

    /// <summary>
    /// Writes the text into a file. The old file is there until the new one is complete. When the file that was opened has been changed by somebody else, nothing is written.
    /// </summary>
    /// <param name="file">The file. It becomes the <see cref="File"/> of the document.</param>
    /// <param name="cancellationToken">Ends the writing. The file stays as it was.</param>
    /// <returns><see langword="false"/> when somebody else has changed the file since it was read or saved. Ask, and call the method that replaces it.</returns>
    /// <inheritdoc cref="SaveAsync(FileGrant, bool, CancellationToken)" path="/remarks"/>
    /// <inheritdoc cref="SaveAsync(FileGrant, bool, CancellationToken)" path="/exception"/>
    public Task<bool> SaveAsync(FileGrant file, CancellationToken cancellationToken = default) => SaveAsync(file, replacesChanges: false, cancellationToken);

    /// <summary>Writes the text into a file. The old file is there until the new one is complete.</summary>
    /// <param name="file">The file. It becomes the <see cref="File"/> of the document.</param>
    /// <param name="replacesChanges">Whether it also writes when somebody else has changed the file since it was read or saved.</param>
    /// <param name="cancellationToken">Ends the writing. The file stays as it was.</param>
    /// <returns><see langword="false"/> when somebody else has changed the file and nothing was written.</returns>
    /// <remarks>It writes the text as it is now. What is changed while it writes makes the document modified again.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">The encoding of <see cref="Format"/> does not have a character of the text.</exception>
    /// <exception cref="IOException">The file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The application is not allowed to write it.</exception>
    /// <exception cref="InvalidOperationException">The document belongs to another thread, or its file is not read to its end.</exception>
    public async Task<bool> SaveAsync(FileGrant file, bool replacesChanges, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        _version.VerifyAccess();
        VerifyIsReady();
        var content = new TextContent(CurrentSnapshot, _format);

        // One after the other: two at once could leave the older text.
        var before = _saving;
        var ended = new TaskCompletionSource();
        _saving = ended.Task;
        try
        {
            // What follows needs the thread of the document, so this method comes back to it after each wait.
            await before;
            var isSame = IsSameFile(file, File);
            if (isSame && !replacesChanges && await HasChangedAsync(file, _stamp, cancellationToken))
            {
                return false;
            }

            var stamp = await Task.Run(() => WriteAsync(file, content, cancellationToken), cancellationToken);
            TellRunsOfInfo();
            (File, _stamp) = (file, stamp);
            MarkSaved(content.Snapshot);
            return true;
        }
        finally
        {
            ended.SetResult();
        }
    }

    /// <summary>Gets whether somebody else has changed <see cref="File"/> since it was read or saved. Ask for it when a window becomes active.</summary>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns><see langword="false"/> also without a file, and when the file is gone.</returns>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    /// <exception cref="IOException">The system does not tell it.</exception>
    public async Task<bool> HasFileChangedAsync(CancellationToken cancellationToken = default)
    {
        await _saving;
        return File is { } file && !IsLoading && await HasChangedAsync(file, _stamp, cancellationToken);
    }

    /// <summary>Reads <see cref="File"/> again. The steps of undo are gone after it. Until then <see cref="IsLoading"/> is <see langword="true"/>, so that nobody writes into the text that goes away.</summary>
    /// <param name="cancellationToken">Ends the reading. The document stays as it was.</param>
    /// <returns>A task that ends when the new text is there.</returns>
    /// <exception cref="InvalidOperationException">The document belongs to another thread, has no file, or its file is still read.</exception>
    /// <exception cref="InvalidDataException">The file is no text.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The application is not allowed to read it.</exception>
    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        if (IsLoading || File is not { } file)
        {
            throw new InvalidOperationException(IsLoading ? "The file is still read." : "The document has no file.");
        }

        TellRunsOfInfo();
        _isLoading = true;
        TextContent content;
        FileStamp? stamp;
        try
        {
            await _saving;
            (content, stamp) = await Task.Run(() => ReadAsync(file, cancellationToken), cancellationToken);
        }
        finally
        {
            TellRunsOfInfo();
            _isLoading = false;
        }

        _loadError = null;
        Load(content);
        _stamp = stamp;
    }

    private void VerifyIsReady()
    {
        if (_isLoading || _loadError is not null)
        {
            throw new InvalidOperationException(_isLoading ? "The file is still read." : "The file could not be read to its end, so its text cannot be changed or saved.");
        }
    }

    private static bool IsSameFile(FileGrant file, FileGrant? other) => ReferenceEquals(file, other) || (file.Path is { } path && path == other?.Path);

    private static async Task<bool> HasChangedAsync(FileGrant file, FileStamp? stamp, CancellationToken cancellationToken)
        => await file.GetStampAsync(cancellationToken).ConfigureAwait(false) is { } now && now != stamp;

    private static async Task<FileStamp?> WriteAsync(FileGrant file, TextContent content, CancellationToken cancellationToken)
    {
        await file.ReplaceAsync(content.WriteAsync, cancellationToken).ConfigureAwait(false);
        return await file.GetStampAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private static async Task<(TextContent Content, FileStamp? Stamp)> ReadAsync(FileGrant file, CancellationToken cancellationToken)
    {
        // The stamp comes first: what is written while it reads is a change.
        var stamp = await file.GetStampAsync(cancellationToken).ConfigureAwait(false);
        var stream = await file.OpenReadAsync(cancellationToken).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            return (await TextContent.ReadAsync(stream, cancellationToken).ConfigureAwait(false), stamp);
        }
    }

    /// <summary>Reads a file on another thread, and gives the pieces to the document on its thread.</summary>
    private sealed class Loader(TextDocument document, Dispatcher dispatcher, FileGrant file, TextEncoding? encoding, CancellationToken cancellationToken)
    {
        private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Lock _lock = new();

        // Under the lock.
        private List<TextEntry> _arrived = [];
        private List<TextEntry> _free = [];
        private TextFormat _format;
        private double? _progress;
        private FileStamp? _stamp;
        private Exception? _error;
        private bool _isAtEnd;
        private bool _isPosted;

        public Task Task => _completion.Task;

        public void Start() => _ = Task.Run(ReadAsync, CancellationToken.None);

        private async Task ReadAsync()
        {
            try
            {
                // The stamp comes first: what is written while it reads is a change.
                var stamp = await file.GetStampAsync(cancellationToken).ConfigureAwait(false);
                var stream = await file.OpenReadAsync(cancellationToken).ConfigureAwait(false);
                await using (stream.ConfigureAwait(false))
                {
                    var length = stream.CanSeek ? stream.Length : 0;
                    var reader = new TextFileReader(stream, encoding);
                    var pieces = new List<TextEntry>();
                    bool hasMore;
                    do
                    {
                        hasMore = await reader.ReadAsync(pieces, cancellationToken).ConfigureAwait(false);
                        lock (_lock)
                        {
                            _arrived.AddRange(pieces);
                            (_format, _stamp, _isAtEnd) = (reader.Format, stamp, !hasMore);
                            _progress = length > 0 ? Math.Min(1, reader.ReadBytes / (double)length) : null;
                        }

                        pieces.Clear();
                        if (!Post())
                        {
                            return;
                        }
                    }
                    while (hasMore);
                }
            }
            catch (Exception exception)
            {
                lock (_lock)
                {
                    (_error, _isAtEnd) = (exception, true);
                }

                Post();
            }
        }

        /// <summary>Asks the document to take what is there. It is asked once, however much comes until it does.</summary>
        /// <returns><see langword="false"/> when the application has ended.</returns>
        private bool Post()
        {
            lock (_lock)
            {
                if (_isPosted)
                {
                    return true;
                }

                _isPosted = true;
            }

            try
            {
                dispatcher.Post(static loader => loader.Give(), this);
                return true;
            }
            catch (InvalidOperationException)
            {
                _completion.TrySetCanceled(CancellationToken.None);
                return false;
            }
        }

        private void Give()
        {
            List<TextEntry> pieces;
            bool isAtEnd;
            lock (_lock)
            {
                (pieces, _arrived, _free) = (_arrived, _free, _arrived);
                (_isPosted, isAtEnd) = (false, _isAtEnd);
                (document._format, document._stamp, document._loadError) = (_format, _stamp, _error);
                (document._loadProgress, document._isLoading) = (isAtEnd ? null : _progress, !isAtEnd);
            }

            document.Append(pieces);
            pieces.Clear();
            if (isAtEnd)
            {
                End();
            }
        }

        private void End()
        {
            switch (document._loadError)
            {
                case null:
                    _completion.TrySetResult();
                    break;
                case OperationCanceledException:
                    _completion.TrySetCanceled(cancellationToken);
                    break;
                case var error:
                    _completion.TrySetException(error);

                    // LoadError tells it too, so nobody has to wait for the task.
                    _ = _completion.Task.Exception;
                    break;
            }
        }
    }

    /// <summary>Adds what was read of the file.</summary>
    private void Append(List<TextEntry> pieces)
    {
        TellRunsOfInfo();
        if (pieces.Count > 0)
        {
            Change(TextNode.GetLength(_root), 0, CollectionsMarshal.AsSpan(pieces));
            _stepChanges.Clear();
        }

        _savedRoot = _root;
        _owner = GetNewOwner();
    }
}
