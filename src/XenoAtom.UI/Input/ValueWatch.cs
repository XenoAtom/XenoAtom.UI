// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Input;

/// <summary>Tells the app each new value of something, while a visual is in a window.</summary>
internal abstract class ValueWatch
{
    /// <summary>Begins to look. The visual has come into a window.</summary>
    public abstract void Start(Visual visual, Window window);

    /// <summary>Ends it. Nothing keeps the visual in memory any more, also when the values stay longer than it does.</summary>
    public abstract void Stop();
}

/// <inheritdoc/>
/// <param name="read">Reads the value.</param>
/// <param name="changed">Gets the first value, and each that is another one than the last.</param>
internal sealed class ValueWatch<T>(Func<T> read, Action<T> changed) : ValueWatch
{
    private ReadRun? _read;
    private TellRun? _tell;
    private T? _value;
    private bool _hasValue;

    public override void Start(Visual visual, Window window)
    {
        if (_read is null)
        {
            (_read, _tell) = (new ReadRun(this, visual, window), new TellRun(this, visual, window));
            window.Queue.Enqueue(_read);
        }
    }

    public override void Stop()
    {
        _read?.Dispose();
        _tell?.Dispose();
        (_read, _tell) = (null, null);
    }

    /// <summary>Reads the value, after the layout: a function that reads a size gets the one of this frame.</summary>
    private sealed class ReadRun(ValueWatch<T> watch, Visual visual, Window window) : Run
    {
        public override int Order => Phase.Group.GetOrder(visual.Depth);

        public override string ToString() => $"What {visual} watches";

        protected override void Execute()
        {
            var value = watch.Read();
            if (!watch._hasValue || !EqualityComparer<T>.Default.Equals(value, watch._value))
            {
                (watch._value, watch._hasValue) = (value, true);
                watch._tell?.Ask();
            }
        }

        protected override void OnInvalidated(in RunInvalidation invalidation) => window.Queue.Enqueue(this, invalidation);
    }

    /// <summary>Tells the value. It is a run of its own that depends on nothing, because the app can change what the other one has read, such as who has the keyboard.</summary>
    private sealed class TellRun(ValueWatch<T> watch, Visual visual, Window window) : Run
    {
        public override int Order => Phase.Group.GetOrder(visual.Depth);

        public override string ToString() => $"What follows from a value that {visual} watches";

        public void Ask()
        {
            if (IsInvalid)
            {
                window.Queue.Enqueue(this);
            }
            else
            {
                Invalidate();
            }
        }

        protected override void Execute()
        {
            using (Untracked())
            {
                watch.Tell();
            }
        }

        protected override void OnInvalidated(in RunInvalidation invalidation) => window.Queue.Enqueue(this, invalidation);
    }

    private T Read() => read();

    private void Tell() => changed(_value!);
}
