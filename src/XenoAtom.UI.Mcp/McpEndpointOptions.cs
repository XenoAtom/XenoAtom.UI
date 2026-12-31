// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Mcp;

/// <summary>What a <see cref="McpEndpoint"/> allows, and how it shows others that an agent is there.</summary>
public sealed record McpEndpointOptions
{
    /// <summary>Gets whether others can only look: an action and a new value of a property are refused.</summary>
    public bool IsReadOnly { get; init; }

    /// <summary>Gets the folder for the file by which a tool finds the application, or <see langword="null"/> for <see cref="RunningApp.DefaultFolder"/>.</summary>
    public string? Folder { get; init; }

    /// <summary>Gets how long a call waits for the UI thread before it says that the application hangs. This is real time, also in a test.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public TimeSpan Patience
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
            field = value;
        }
    } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Gets whether the user sees what an agent does: a pointer with its name goes where it clicks, and a text comes letter by letter. Without it everything happens at once and
    /// nothing is drawn. It is on by default.
    /// </summary>
    public bool ShowsAgents { get; init; } = true;

    /// <summary>
    /// Gets how long an application that ends waits for those who follow it. It takes some milliseconds, and nobody can hold the application open for longer. A test on a busy computer needs more.
    /// </summary>
    internal TimeSpan LastTime { get; init; } = TimeSpan.FromMilliseconds(300);
}
