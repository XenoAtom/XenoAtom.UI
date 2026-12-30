// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl;

/// <summary>What other threads ask of a part of SDL that works only on the window thread. It waits for the next turn there.</summary>
/// <param name="wake">Wakes the window thread.</param>
internal sealed class WindowThreadRequests(Action wake)
{
    private readonly Queue<IRequest> _requests = new();
    private readonly CancellationTokenSource _closing = new();
    private bool _isClosed;

    private interface IRequest
    {
        void Run();

        void Cancel();
    }

    /// <summary>Gets what ends with <see cref="Close"/>, for something that goes on after the window thread has begun with it, such as a question to a person.</summary>
    public CancellationToken Closing => _closing.Token;

    /// <summary>Asks for something. Any thread can call it.</summary>
    /// <param name="work">What the window thread does. Its exception goes to the one who waits.</param>
    /// <param name="cancellationToken">Takes it back while the window thread has not begun with it. What has begun ends, and its result comes.</param>
    public Task<T> Ask<T>(Func<T> work, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled<T>(cancellationToken);
        }

        var request = new Request<T>(work, cancellationToken);
        var isClosed = false;
        lock (_requests)
        {
            isClosed = _isClosed;
            if (!isClosed)
            {
                _requests.Enqueue(request);
            }
        }

        if (isClosed)
        {
            request.Cancel();
            return request.Task;
        }

        wake();
        return request.Task;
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

        // Nothing of the one who waits runs on the window thread.
        _ = _closing.CancelAsync();
    }

    private sealed class Request<T> : TaskCompletionSource<T>, IRequest
    {
        private readonly Func<T> _work;
        private readonly CancellationTokenRegistration _cancellation;

        // The window thread has it, or nobody: the first one of Run and Cancel decides.
        private int _isTaken;

        public Request(Func<T> work, CancellationToken cancellationToken) : base(TaskCreationOptions.RunContinuationsAsynchronously)
        {
            _work = work;
            _cancellation = cancellationToken.UnsafeRegister(static request => ((Request<T>)request!).Cancel(), this);
        }

        public void Run()
        {
            if (Interlocked.Exchange(ref _isTaken, 1) != 0)
            {
                return;
            }

            _cancellation.Unregister();
            try
            {
                TrySetResult(_work());
            }
            catch (Exception exception)
            {
                TrySetException(exception);
            }
        }

        public void Cancel()
        {
            if (Interlocked.Exchange(ref _isTaken, 1) == 0)
            {
                // The token can live longer than the application.
                _cancellation.Unregister();
                TrySetCanceled();
            }
        }
    }
}
