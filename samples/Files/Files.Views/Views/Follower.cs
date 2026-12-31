// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;

namespace Files.Views;

/// <summary>Reads something, and gives it to a function each time when it is another one. It is for what is no visual, such as the disk.</summary>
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

    /// <summary>Begins to follow, and ends with the window. Without an end it would keep the window in memory, as long as it follows something that stays, such as the theme.</summary>
    /// <param name="session">The session of the window.</param>
    public void StartWith(FilesSession session)
    {
        session.EndWithThis(this);
        Start();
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
