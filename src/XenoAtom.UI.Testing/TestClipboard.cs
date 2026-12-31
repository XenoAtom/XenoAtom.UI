// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Mcp.Offline;

namespace XenoAtom.UI.Testing;

/// <summary>The clipboard of a <see cref="TestApplication"/>. It is only for this application, and not the one of the computer.</summary>
public sealed class TestClipboard : IPlatformClipboard
{
    private readonly TestApplication _app;
    private readonly PlayedClipboard _clipboard = new();
    private readonly List<TaskCompletionSource> _waiting = [];

    internal TestClipboard(TestApplication app) => _app = app;

    /// <summary>Gets or sets all that is in it, or <see langword="null"/> when there is nothing. A test sets it as another application does.</summary>
    public ClipboardData? Data
    {
        get => _clipboard.Data;
        set => _clipboard.Data = value;
    }

    /// <summary>Gets or sets the text in it, or <see langword="null"/> when there is none. A new text takes the place of everything.</summary>
    public string? Text
    {
        get => Data?.Text;
        set => Data = value is null ? null : new ClipboardData { Text = value };
    }

    /// <summary>
    /// Gets or sets whether the answers wait, as when another program is slow. When it becomes <see langword="false"/>, all that wait get theirs, and the
    /// application is quiet again.
    /// </summary>
    public bool IsBusy
    {
        get;
        set
        {
            field = value;
            if (value)
            {
                return;
            }

            foreach (var waiting in _waiting)
            {
                waiting.SetResult();
            }

            _waiting.Clear();
            _app.Turn();
        }
    }

    /// <summary>Gets or sets whether the system refuses, as when another program holds the clipboard.</summary>
    public bool Fails { get; set; }

    /// <summary>Gives up all answers that wait, as a system does when the application ends.</summary>
    internal void Cancel()
    {
        foreach (var waiting in _waiting)
        {
            waiting.SetCanceled();
        }

        _waiting.Clear();
        _app.Turn();
    }

    /// <inheritdoc/>
    public async ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        await Answer(cancellationToken).ConfigureAwait(false);
        return Text;
    }

    /// <inheritdoc/>
    public async ValueTask SetTextAsync(string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        await Answer(cancellationToken).ConfigureAwait(false);
        Text = text;
    }

    /// <inheritdoc/>
    public async ValueTask SetAsync(ClipboardData data, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);
        await Answer(cancellationToken).ConfigureAwait(false);
        Data = data;
    }

    /// <inheritdoc/>
    public async ValueTask<byte[]?> GetAsync(string format, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(format);
        await Answer(cancellationToken).ConfigureAwait(false);
        return await _clipboard.GetAsync(format, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask<ClipboardFiles> GetFilesAsync(CancellationToken cancellationToken = default)
    {
        await Answer(cancellationToken).ConfigureAwait(false);
        return await _clipboard.GetFilesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask Answer(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (IsBusy)
        {
            var answer = new TaskCompletionSource();
            _waiting.Add(answer);
            await answer.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        if (Fails)
        {
            throw new InvalidOperationException("The clipboard refuses.");
        }
    }
}
