// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Mcp.Offline;

/// <summary>Dialogs for files that nobody sees. Each one waits until somebody answers it, or its window closes.</summary>
internal sealed class PlayedDialogs : IPlatformDialogs
{
    private readonly List<(FileDialogRequest Request, TaskCompletionSource<FileList> Answer)> _open = [];

    /// <summary>Gets or sets what is called when a dialog opens.</summary>
    public Action<FileDialogRequest>? Opened { get; set; }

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

    public ValueTask<FileList> ShowAsync(FileDialogRequest request, CancellationToken cancellationToken = default)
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
        Opened?.Invoke(request);
        return new ValueTask<FileList>(answer.Task);
    }

    /// <summary>Takes the first dialog that is open, to answer it, or returns <see langword="null"/>.</summary>
    public (FileDialogRequest Request, TaskCompletionSource<FileList> Answer)? Take()
    {
        lock (_open)
        {
            if (_open is not [var first, ..])
            {
                return null;
            }

            _open.RemoveAt(0);
            return first;
        }
    }
}
