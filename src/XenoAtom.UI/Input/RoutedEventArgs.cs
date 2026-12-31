// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>What an event of a control says. Each event has an object of its own, so a handler can keep it over an <c>await</c>.</summary>
public class RoutedEventArgs : EventArgs
{
    /// <summary>Gets the visual where it happened. The visual that hears of it is the sender. Before the event it is <see langword="null"/>.</summary>
    public Visual? Source { get; private set; }

    /// <summary>
    /// Gets whether a program has caused this, and not a person: a test, an agent, a timer, or code that comes after an <c>await</c>.
    /// </summary>
    public bool IsFromProgram { get; private set; } = true;

    /// <summary>Gets or sets whether a visual has used this. Then the others on the way do not hear of it.</summary>
    public bool IsHandled { get; set; }

    internal void Begin(Visual source)
    {
        (Source, IsHandled) = (source, false);
        IsFromProgram = source.SystemWindow?.PersonActedAt is null;
    }
}
