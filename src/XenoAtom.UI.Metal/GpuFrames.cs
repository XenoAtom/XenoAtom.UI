// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Metal;

/// <summary>Knows what has become of the frames that all windows have given to one renderer. Metal tells it on a thread of its own, and only after a frame was shown.</summary>
internal sealed class GpuFrames : IDisposable
{
    // So many frames in a row can fail before the queue counts as broken, beside those that the GPU already had at the first failure: they can fail for the same reason.
    internal const int MaxFailures = 4;

    private readonly Lock _lock = new();
    private readonly MTLCommandBufferHandler _handler;
    private readonly Action<GpuFrames> _failed;
    private int _waiting;
    private int _failuresInARow;
    private int _limit;
    private volatile int _failureCount;
    private volatile bool _isBroken;
    private volatile bool _hasDrawn;

    /// <param name="failed">Called after each frame that has failed, on a thread of Metal.</param>
    public GpuFrames(Action<GpuFrames> failed)
    {
        _failed = failed;
        _handler = new MTLCommandBufferHandler(commands => OnCompleted(commands.Status() == MTLCommandBufferStatus.MTLCommandBufferStatusError));
    }

    /// <summary>Gets how many frames the GPU could not draw.</summary>
    public int FailureCount => _failureCount;

    /// <summary>Gets whether the GPU draws nothing any more. After some failures, macOS ignores all that comes from a queue, and only another one helps.</summary>
    public bool IsBroken => _isBroken;

    /// <summary>Gets whether the GPU has drawn a frame.</summary>
    public bool HasDrawn => _hasDrawn;

    /// <summary>Called before a frame is given to the GPU, and after the renderer has recorded it: the renderer then hears of a failure first.</summary>
    public void Watch(MTLCommandBufferProtocol commands)
    {
        commands.AddCompletedHandler(_handler);
        OnGiven();
    }

    /// <summary>Lets the handler go. Metal keeps it for the frames that it still has.</summary>
    public void Dispose() => _handler.Dispose();

    internal void OnGiven()
    {
        lock (_lock)
        {
            _waiting++;
        }
    }

    internal void OnCompleted(bool hasFailed)
    {
        lock (_lock)
        {
            _waiting--;
            if (!hasFailed)
            {
                _hasDrawn = true;
                _failuresInARow = 0;
                return;
            }

            if (_failuresInARow++ == 0)
            {
                _limit = _waiting + MaxFailures;
            }

            _isBroken |= _failuresInARow > _limit;
            _failureCount++;
        }

        _failed(this);
    }
}
