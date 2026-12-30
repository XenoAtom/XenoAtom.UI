// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SDL3;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>The clipboard of the system. SDL uses it only on the window thread, so what others ask for waits for the next turn there.</summary>
/// <remarks>On X11 another program gives the text itself, and SDL waits for it up to a second.</remarks>
internal sealed class SdlClipboard(Action wake) : IPlatformClipboard
{
    private readonly Queue<Request> _requests = new();
    private bool _isClosed;

    public ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default) => new(Ask(null, cancellationToken));

    public ValueTask SetTextAsync(string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new ValueTask(Ask(text, cancellationToken));
    }

    /// <summary>Does what was asked for, on the window thread.</summary>
    public void Run()
    {
        while (true)
        {
            Request? request;
            lock (_requests)
            {
                if (!_requests.TryDequeue(out request))
                {
                    return;
                }
            }

            request.Run();
        }
    }

    /// <summary>Gives up what still waits, and what comes later.</summary>
    public void Close()
    {
        lock (_requests)
        {
            _isClosed = true;
            while (_requests.TryDequeue(out var request))
            {
                request.TrySetCanceled();
            }
        }
    }

    private Task<string?> Ask(string? newText, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled<string?>(cancellationToken);
        }

        var request = new Request(newText);
        lock (_requests)
        {
            if (_isClosed)
            {
                return Task.FromCanceled<string?>(new CancellationToken(canceled: true));
            }

            _requests.Enqueue(request);
        }

        wake();
        return cancellationToken.CanBeCanceled ? request.Task.WaitAsync(cancellationToken) : request.Task;
    }

    private sealed class Request(string? newText) : TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously)
    {
        public void Run()
        {
            if (newText is null)
            {
                TrySetResult(SDL.HasClipboardText() ? SDL.GetClipboardText() : null);
            }
            else if (SDL.SetClipboardText(newText))
            {
                TrySetResult(null);
            }
            else
            {
                TrySetException(new InvalidOperationException($"The clipboard does not take the text: {SDL.GetError()}"));
            }
        }
    }
}
