// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace SystemApp.Model;

/// <summary>A computer: this one, one behind a connection, or one that is only played.</summary>
public interface ISystemSource
{
    /// <summary>Gets the name of the computer.</summary>
    string Name { get; }

    /// <summary>Gets whether its entries are services, and not processes.</summary>
    bool HasServices { get; }

    /// <summary>Gets how much time is between two snapshots.</summary>
    TimeSpan Interval { get; }

    /// <summary>Measures. The app asks again only after the answer.</summary>
    /// <param name="cancellationToken">Ends the call.</param>
    /// <returns>The snapshot.</returns>
    /// <exception cref="IOException">The computer does not answer.</exception>
    ValueTask<SystemSnapshot> ReadAsync(CancellationToken cancellationToken = default);

    /// <summary>Does something with a process or a service.</summary>
    /// <param name="key">The process or the service.</param>
    /// <param name="run">The run that the user has seen. When another one has its id now, nothing happens. To start a service it is <see langword="null"/>.</param>
    /// <param name="action">One action.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    /// <returns>What came of it.</returns>
    /// <exception cref="IOException">The computer does not answer.</exception>
    ValueTask<ActionResult> ActAsync(EntryKey key, RunKey? run, EntryActions action, CancellationToken cancellationToken = default);
}

/// <summary>What came of an action.</summary>
public enum ActionResult
{
    /// <summary>The system has taken it. The next snapshots show what it does.</summary>
    Done,

    /// <summary>It has ended already.</summary>
    Gone,

    /// <summary>Its id belongs to another program now, which was left alone.</summary>
    Replaced,

    /// <summary>This user may not do it.</summary>
    Refused,

    /// <summary>It has no window that could be asked to close.</summary>
    CannotBeAsked,
}
