// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Inspection;

/// <summary>What a tool gets to know about a <see cref="Command"/>, see <see cref="AppInspector.GetCommands"/>.</summary>
public sealed record CommandInfo
{
    /// <summary>Gets what a user reads on a button and in a menu.</summary>
    public required string Text { get; init; }

    /// <summary>Gets what it does, or <see langword="null"/>.</summary>
    public string? Description { get; init; }

    /// <summary>Gets the keys as the system writes them, such as <c>Ctrl+S</c>, or <see langword="null"/>.</summary>
    public string? Gesture { get; init; }

    /// <summary>Gets whether it can run now.</summary>
    public bool IsEnabled { get; init; }

    /// <summary>Gets whether it runs now. Then it is off.</summary>
    public bool IsRunning { get; init; }

    /// <summary>Gets whether what it turns on and off is on, or <see langword="null"/> when it turns nothing on.</summary>
    public bool? IsChecked { get; init; }

    /// <summary>Gets how much users need it.</summary>
    public CommandImportance Importance { get; init; }

    /// <summary>Gets the visual to which it belongs, or no node for a command of the application.</summary>
    public NodeRef Owner { get; init; }
}
