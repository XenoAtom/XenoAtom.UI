// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>
/// Lets an await in a function of the app come back to the UI thread. In a turn it does so anyway. A test calls methods between two turns, where its own await must not wait for the application:
/// there, the function would go on on another thread, and nobody would hear of its exception.
/// </summary>
internal readonly ref struct LoopContext
{
    private readonly SynchronizationContext? _outer;
    private readonly bool _isSet;

    private LoopContext(SynchronizationContext? outer) => (_outer, _isSet) = (outer, true);

    /// <summary>Begins with the application of this thread, if there is one.</summary>
    public static LoopContext Enter()
    {
        var outer = SynchronizationContext.Current;
        if (Application.CurrentOrNull?.Context is not { } context || ReferenceEquals(context, outer))
        {
            return default;
        }

        SynchronizationContext.SetSynchronizationContext(context);
        return new LoopContext(outer);
    }

    public void Dispose()
    {
        if (_isSet)
        {
            SynchronizationContext.SetSynchronizationContext(_outer);
        }
    }
}
