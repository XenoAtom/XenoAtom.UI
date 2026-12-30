// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl;

/// <summary>What other threads ask of a part of SDL that works only on the window thread. It waits for the next turn there.</summary>
/// <param name="wake">Wakes the window thread.</param>
internal sealed class WindowThreadRequests(Action wake)
{
    private readonly Queue<IRequest> _requests = new();
    private bool _isClosed;

    private interface IRequest
    {
        void Run();

        void Cancel();
    }

    /// <summary>Asks for something. Any thread can call it.</summary>
    /// <param name="work">What the window thread does. Its exception goes to the one who waits.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    public Task<T> Ask<T>(Func<T> work, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled<T>(cancellationToken);
        }

        var request = new Request<T>(work);
        lock (_requests)
        {
            if (_isClosed)
            {
                return Task.FromCanceled<T>(new CancellationToken(canceled: true));
            }

            _requests.Enqueue(request);
        }

        wake();
        return cancellationToken.CanBeCanceled ? request.Task.WaitAsync(cancellationToken) : request.Task;
    }

    /// <summary>Does what was asked for, on the window thread.</summary>
    public void Run()
    {
        while (true)
        {
            IRequest? request;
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
                request.Cancel();
            }
        }
    }

    private sealed class Request<T>(Func<T> work) : TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously), IRequest
    {
        public void Run()
        {
            try
            {
                TrySetResult(work());
            }
            catch (Exception exception)
            {
                TrySetException(exception);
            }
        }

        public void Cancel() => TrySetCanceled();
    }
}
