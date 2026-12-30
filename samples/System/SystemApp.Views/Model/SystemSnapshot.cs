// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Controls;

namespace SystemApp.Model;

/// <summary>What was measured at one moment.</summary>
public sealed record SystemSnapshot
{
    /// <summary>Gets the load of all processors together from 0 to 100, or <see cref="double.NaN"/> when nobody knows it yet.</summary>
    public double Load { get; init; } = double.NaN;

    /// <summary>Gets the bytes of memory that are in use.</summary>
    public long MemoryUsed { get; init; }

    /// <summary>Gets the bytes of memory of the computer.</summary>
    public long MemoryTotal { get; init; }

    /// <summary>Gets the processes or services.</summary>
    public required ImmutableArray<EntrySample> Entries { get; init; }

    /// <summary>Gets the disks.</summary>
    public ImmutableArray<DiskSample> Disks { get; init; } = [];

    /// <summary>Gets what services have written since the last snapshot.</summary>
    public ImmutableArray<EntryMessage> Messages { get; init; } = [];
}

/// <summary>A process or a service at one moment.</summary>
/// <param name="Key">What stays the same.</param>
/// <param name="Name">Its name.</param>
public sealed record EntrySample(EntryKey Key, string Name)
{
    /// <summary>Gets the run that somebody sees, or <see langword="null"/> when it does not run, or when nobody may read its start.</summary>
    public RunKey? Run { get; init; }

    /// <summary>Gets what it does.</summary>
    public EntryState State { get; init; } = EntryState.Running;

    /// <summary>Gets one sentence about it, or <see langword="null"/>.</summary>
    public string? Summary { get; init; }

    /// <summary>Gets its part of the load of the computer from 0 to 100, or <see cref="double.NaN"/> when nobody knows it.</summary>
    public double Load { get; init; } = double.NaN;

    /// <summary>Gets its bytes of memory.</summary>
    public long Memory { get; init; }

    /// <summary>Gets what this user may do with it.</summary>
    public EntryActions Actions { get; init; }
}

/// <summary>A line of a service.</summary>
/// <param name="Key">The service.</param>
/// <param name="Severity">How important the line is.</param>
/// <param name="Text">The line.</param>
public readonly record struct EntryMessage(EntryKey Key, LogSeverity Severity, string Text);

/// <summary>A disk.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Used">The bytes in use.</param>
/// <param name="Total">The bytes that it has.</param>
public sealed record DiskSample(string Name, long Used, long Total);

/// <summary>What a process or a service does.</summary>
public enum EntryState
{
    /// <summary>It runs.</summary>
    Running,

    /// <summary>It changes, for example because it starts.</summary>
    Changing,

    /// <summary>It does not run, and should not.</summary>
    Stopped,

    /// <summary>It does not run, but it should.</summary>
    Failed,
}

/// <summary>What somebody can do with a process or a service.</summary>
[Flags]
public enum EntryActions
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>Asks it to end. It can save its work before.</summary>
    Stop = 1,

    /// <summary>Ends it at once. What it has not saved is lost.</summary>
    ForceStop = 2,

    /// <summary>Starts it.</summary>
    Start = 4,
}
