// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;

namespace Files.Views;

/// <summary>Reads something, and gives it to a function each time when it is another one. A visual has <c>Watch</c> for this, and it ends with its window. This one is for what is no visual, such as the disk, or begins before the window: it has to be disposed.</summary>
internal sealed class Follower<T>(Func<T> read, Action<T> use) : Run
{
    private bool _isPosted;
    private T? _value;

    /// <summary>Begins to follow.</summary>
    public Follower<T> Start()
    {
        // What the function does is not a part of the run, so it may change what was read.
        if (Update())
        {
            use(_value!);
        }

        return this;
    }

    protected override void Execute() => _value = read();

    protected override void OnInvalidated(in RunInvalidation invalidation)
    {
        if (!_isPosted)
        {
            _isPosted = true;
            DiskThread.Tell(Dispatcher, static follower =>
            {
                follower._isPosted = false;
                if (!follower.IsDisposed)
                {
                    follower.Start();
                }
            }, this);
        }
    }
}
