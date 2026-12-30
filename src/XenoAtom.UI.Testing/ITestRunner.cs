// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Testing;

/// <summary>Runs the two parts of an application, on one thread or on two. Only the thread of the test calls it.</summary>
internal interface ITestRunner : IDisposable
{
    /// <summary>Gets whether the application goes on.</summary>
    bool IsRunning { get; }

    /// <summary>Gets whether the next <see cref="Turn"/> has something to do. A frame or a timer that comes later is not work for now.</summary>
    bool HasWork { get; }

    /// <summary>Gets whether the window thread has failed, and nobody has told the test yet.</summary>
    bool HasFailed { get; }

    /// <summary>Gets the bytes that the window thread has allocated until now, or 0 when it is the thread of the test.</summary>
    long AllocatedByWindowThread { get; }

    /// <summary>Gets or sets whether a turn does not wait for the window thread. With one thread this has no effect.</summary>
    bool IsRestless { get; set; }

    /// <summary>Does what is there to do. When it returns, no other thread of the application does anything.</summary>
    void Turn();

    /// <summary>Tells that something has changed that can be work, such as the time.</summary>
    void Wake();

    /// <summary>Sleeps until something is posted, also when that was before this call.</summary>
    void WaitForWork(TimeSpan timeout);
}
