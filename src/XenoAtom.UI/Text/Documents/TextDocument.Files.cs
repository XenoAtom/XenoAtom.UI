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

    // What the app has named when it opened the file. Nobody could find it out when the file is read again.
    private TextEncoding? _encoding;

    /// <summary>Gets the file that was opened or saved last, or <see langword="null"/>.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public FileGrant? File
    {
        get
        {
            ReadInfo();
            return field;
        }
        private set;
    }

    /// <summary>Gets the length and the date of <see cref="File"/> when it was read or saved, or <see langword="null"/> when nobody knows them.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public FileStamp? Stamp
    {
        get
        {
            ReadInfo();
            return _stamp;
        }
    }

    /// <summary>Gets whether the file is still read. What is there can be shown, searched and copied, and <see cref="Replace"/> throws.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public bool IsLoading
    {
        get
        {
            ReadInfo();
            return _isLoading;
        }
    }

    /// <summary>Gets how much of the file is read, from 0 to 1, or <see langword="null"/> when it is not known, or when nothing is read.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public double? LoadProgress
    {
        get
        {
            ReadInfo();
            return _loadProgress;
        }
    }

    /// <summary>Gets why the file could not be read to its end, or <see langword="null"/>. Then the text cannot be changed: the file would lose what is missing here.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public Exception? LoadError
    {
        get
        {
            ReadInfo();
            return _loadError;
        }
    }

    /// <summary>Gets whether <see cref="Replace"/> throws, because the file is still read, or could not be read.</summary>
    /// <exception cref="InvalidOperationException">The document belongs to another thread.</exception>
    public bool IsReadOnly => IsLoading || LoadError is not null;

    /// <summary>
    /// Gets a task that ends when the file is read, also by <see cref="ReloadAsync(CancellationToken)"/>. It fails when the file cannot be read, see <see cref="LoadError"/>. After a reload that has
    /// failed it is the one of before, as the text is.
    /// </summary>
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

        var document = new TextDocument { File = file, _isLoading = true, _encoding = encoding };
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
        _textNews.VerifyAccess();
        VerifyIsReady();
        var content = new TextContent(CurrentSnapshot, _format);

        // What is typed from here on is a step of its own, so undo comes back to the text that is saved.
        CloseStep();

        // One after the other: two at once could leave the older text.
        var before = _saving;
        var ended = new TaskCompletionSource();
        _saving = ended.Task;
        try
        {
            // What follows needs the thread of the document, so this method comes back to it after each wait.
            await before;
            var known = replacesChanges || File is null ? null : new KnownFile(File, _stamp);
            if (known is not null && await known.HasChangedAsync(file, cancellationToken))
            {
                return false;
            }

            var (isWritten, stamp) = await Task.Run(() => WriteAsync(file, content, known, cancellationToken), cancellationToken);
            if (!isWritten)
            {
                return false;
            }

            BeginInfoChange();
            (File, _stamp) = (file, stamp);
            _encoding = _encoding is null ? null : content.Format.Encoding;
            EndInfoChange();
            MarkSaved(content);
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
        return File is { } file && !IsLoading && await new KnownFile(file, _stamp).HasChangedAsync(file, cancellationToken);
    }

    /// <summary>Reads <see cref="File"/> again. The steps of undo are gone after it. Until then <see cref="IsLoading"/> is <see langword="true"/>, so that nobody writes into the text that goes away.</summary>
    /// <param name="cancellationToken">Ends the reading. The document stays as it was.</param>
    /// <returns>A task that ends when the new text is there.</returns>
    /// <exception cref="InvalidOperationException">The document belongs to another thread, has no file, its file is still read, or a step is not ended when the new text comes.</exception>
    /// <exception cref="InvalidDataException">The file is no text.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The application is not allowed to read it.</exception>
    public Task ReloadAsync(CancellationToken cancellationToken = default) => ReloadAsync(keepsSteps: false, cancellationToken);

    /// <summary>Reads <see cref="File"/> again. Until then <see cref="IsLoading"/> is <see langword="true"/>, so that nobody writes into the text that goes away.</summary>
    /// <param name="keepsSteps">
    /// Whether the new text is one more step, and undo gives back what was there before. Only the part that is different changes, so carets and folds stay. The text of before stays in
    /// memory, so do not use it for a large file that changes all the time.
    /// </param>
    /// <param name="cancellationToken">Ends the reading. The document stays as it was.</param>
    /// <returns>A task that ends when the new text is there.</returns>
    /// <inheritdoc cref="ReloadAsync(CancellationToken)" path="/exception"/>
    public Task ReloadAsync(bool keepsSteps, CancellationToken cancellationToken = default) => ReloadFromAsync(null, keepsSteps, cancellationToken);

    /// <summary>
    /// Reads a file in the place of this text, also when the document has no file yet, such as a text that was kept while its file was gone. Until then <see cref="IsLoading"/> is <see langword="true"/>.
    /// </summary>
    /// <param name="file">The file. It becomes the <see cref="File"/> of the document when it is read.</param>
    /// <param name="keepsSteps">Whether the new text is one more step, and undo gives back what was there before.</param>
    /// <param name="cancellationToken">Ends the reading. The document stays as it was.</param>
    /// <returns>A task that ends when the new text is there.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The document belongs to another thread, its file is still read, or a step is not ended when the new text comes.</exception>
    /// <exception cref="InvalidDataException">The file is no text.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The application is not allowed to read it.</exception>
    public Task ReloadAsync(FileGrant file, bool keepsSteps, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        return ReloadFromAsync(file, keepsSteps, cancellationToken);
    }

    private async Task ReloadFromAsync(FileGrant? other, bool keepsSteps, CancellationToken cancellationToken)
    {
        if (IsLoading || (other ?? File) is null)
        {
            throw new InvalidOperationException(IsLoading ? "The file is still read." : "The document has no file.");
        }

        var before = Loading;
        try
        {
            await (Loading = ReadAgainAsync(other, keepsSteps, cancellationToken));
        }
        catch
        {
            Loading = before;
            throw;
        }
    }

    private async Task ReadAgainAsync(FileGrant? other, bool keepsSteps, CancellationToken cancellationToken)
    {
        BeginInfoChange();
        _isLoading = true;
        EndInfoChange();
        FileGrant file;
        TextContent content;
        FileStamp? stamp;
        TextDifference? difference;
        try
        {
            await _saving;

            // A text that is not whole is nothing to come back to.
            var old = keepsSteps && _loadError is null ? CurrentSnapshot : null;

            // It can be another one now.
            (file, var encoding) = (other ?? File!, _encoding);
            (content, stamp, difference) = await Task.Run(
                async () =>
                {
                    var (content, stamp) = await ReadAsync(file, encoding, cancellationToken).ConfigureAwait(false);
                    return (content, stamp, old is null ? null : TextDifference.Find(old, content.Snapshot));
                },
                cancellationToken);
        }
        finally
        {
            BeginInfoChange();
            _isLoading = false;
            EndInfoChange();
        }

        if (difference is null)
        {
            BeginAgain(content);
        }
        else
        {
            CloseStep();
            using (BeginStep())
            {
                Replace(difference.Start, difference.Length, difference.Text);
                Format = content.Format;
            }

            MarkSaved();
        }

        BeginInfoChange();
        (File, _loadError, _stamp) = (file, null, stamp);
        EndInfoChange();
    }

    /// <summary>Tells the document that its file has another name or is somewhere else now, because the app has moved it. Nothing is read or written, and the text and its steps stay.</summary>
    /// <param name="file">The same file at its new place.</param>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The document belongs to another thread, or has no file.</exception>
    public void MoveTo(FileGrant file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (File is null)
        {
            throw new InvalidOperationException("The document has no file.");
        }

        BeginInfoChange();
        File = file;
        EndInfoChange();
    }

    private void VerifyIsReady()
    {
        if (_isLoading || _loadError is not null)
        {
            throw new InvalidOperationException(_isLoading ? "The file is still read." : "The file could not be read to its end, so its text cannot be changed or saved.");
        }
    }

    /// <summary>Writes the file. It writes nothing when it is the known one, and somebody else has changed it meanwhile.</summary>
    private static async Task<(bool IsWritten, FileStamp? Stamp)> WriteAsync(FileGrant file, TextContent content, KnownFile? known, CancellationToken cancellationToken)
    {
        var hasChanged = false;
        var length = 0L;
        try
        {
            return (true, await file.ReplaceAndGetStampAsync(WriteAndAskAsync, () => length, cancellationToken).ConfigureAwait(false));
        }
        catch when (hasChanged)
        {
            return (false, null);
        }

        async Task WriteAndAskAsync(Stream stream, CancellationToken cancel)
        {
            length = await content.WriteAndCountAsync(stream, cancel).ConfigureAwait(false);

            // A large text takes a while. This is the last moment in which an error leaves the old file.
            if (known is not null && await known.HasChangedAsync(file, cancel).ConfigureAwait(false))
            {
                hasChanged = true;
                throw new IOException("Somebody else has changed the file.");
            }
        }
    }

    private static async Task<(TextContent Content, FileStamp? Stamp)> ReadAsync(FileGrant file, TextEncoding? encoding, CancellationToken cancellationToken)
    {
        // The stamp comes first: what is written while it reads is a change.
        var stamp = await file.GetStampAsync(cancellationToken).ConfigureAwait(false);
        var stream = await file.OpenReadAsync(cancellationToken).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            return (await TextContent.ReadAsync(stream, encoding, cancellationToken).ConfigureAwait(false), stamp);
        }
    }

    /// <summary>The file of the document, as it was when it was read or saved.</summary>
    private sealed record KnownFile(FileGrant File, FileStamp? Stamp)
    {
        /// <summary>Gets whether a file is this one, and somebody else has changed it.</summary>
        public async Task<bool> HasChangedAsync(FileGrant file, CancellationToken cancellationToken)
        {
            if (await file.GetStampAsync(cancellationToken).ConfigureAwait(false) is not { } now || now == Stamp)
            {
                return false;
            }

            // A file has many paths: a link, a link to a folder around it, a second name, or other letters where these are the same. All of them have the same stamp.
            return ReferenceEquals(file, File) || (file.Path is { } path && path == File.Path) || now == await File.GetStampAsync(cancellationToken).ConfigureAwait(false);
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
        private bool _isGiven;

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
                // The last part can be given already, with one that was asked for before. From then on others change the document.
                if (_isPosted || _isGiven)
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
            document.BeginInfoChange();
            List<TextEntry> pieces;
            bool isAtEnd;
            lock (_lock)
            {
                (pieces, _arrived, _free) = (_arrived, _free, _arrived);
                (_isPosted, isAtEnd) = (false, _isAtEnd);
                _isGiven = isAtEnd;
                (document._format, document._stamp, document._loadError) = (_format, _stamp, _error);
                (document._loadProgress, document._isLoading) = (isAtEnd ? null : _progress, !isAtEnd);
            }

            document.Append(pieces);
            document.EndInfoChange();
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
        if (pieces.Count > 0)
        {
            Change(TextNode.GetLength(_root), 0, CollectionsMarshal.AsSpan(pieces));
            _stepChanges.Clear();
        }

        (_savedRoot, _savedFormat) = (_root, _format);
        _owner = GetNewOwner();
    }
}
