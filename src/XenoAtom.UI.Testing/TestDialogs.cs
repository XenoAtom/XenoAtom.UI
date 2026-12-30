// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Testing;

/// <summary>The dialogs of the system for a <see cref="TestApplication"/>. No dialog appears, and the test is the user who answers.</summary>
public sealed class TestDialogs : IPlatformDialogs
{
    private readonly TestApplication _app;
    private readonly List<(FileDialogRequest Request, TaskCompletionSource<FileList> Answer)> _open = [];

    internal TestDialogs(TestApplication app) => _app = app;

    /// <summary>Gets the dialogs that wait for an answer, the first one first. Each window can have one.</summary>
    public IReadOnlyList<FileDialogRequest> Open
    {
        get
        {
            lock (_open)
            {
                return [.. _open.Select(static open => open.Request)];
            }
        }
    }

    /// <summary>Chooses files or a folder in the first dialog that is open. Nothing has to be there on the disk.</summary>
    /// <param name="paths">The paths. Without one, the user cancels.</param>
    /// <exception cref="InvalidOperationException">No dialog is open.</exception>
    public void Answer(params IEnumerable<string> paths) => Answer(new FileList(paths));

    /// <summary>Chooses files or a folder in the first dialog that is open, such as grants without a path.</summary>
    /// <param name="files">The files. Without one, the user cancels.</param>
    /// <exception cref="ArgumentNullException"><paramref name="files"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">No dialog is open.</exception>
    public void Answer(FileList files)
    {
        ArgumentNullException.ThrowIfNull(files);
        _app.Record(files.Count == 0 ? "cancel the dialog of the system" : $"choose {files} in the dialog of the system");

        // Not in Run: there, what waits would go on in the thread pool, and Turn would not wait for it.
        Take().TrySetResult(files);
        _app.Turn();
    }

    /// <summary>Cancels the first dialog that is open.</summary>
    /// <exception cref="InvalidOperationException">No dialog is open.</exception>
    public void Cancel() => Answer(FileList.Empty);

    /// <summary>Lets the first dialog that is open end as when the system cannot show it.</summary>
    /// <param name="reason">Why it cannot.</param>
    /// <exception cref="InvalidOperationException">No dialog is open.</exception>
    public void Fail(string reason)
    {
        _app.Record("the system cannot show the dialog");
        Take().TrySetException(new IOException(reason));
        _app.Turn();
    }

    ValueTask<FileList> IPlatformDialogs.ShowAsync(FileDialogRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var answer = new TaskCompletionSource<FileList>();
        lock (_open)
        {
            _open.Add((request, answer));
        }

        cancellationToken.Register(() =>
        {
            lock (_open)
            {
                _open.RemoveAll(open => ReferenceEquals(open.Answer, answer));
            }

            answer.TrySetCanceled(cancellationToken);
        });
        return new ValueTask<FileList>(answer.Task);
    }

    private TaskCompletionSource<FileList> Take()
    {
        lock (_open)
        {
            if (_open is not [var (_, answer), ..])
            {
                throw new InvalidOperationException("No dialog of the system is open.");
            }

            _open.RemoveAt(0);
            return answer;
        }
    }
}
