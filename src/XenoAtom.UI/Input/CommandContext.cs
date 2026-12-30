// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>What a <see cref="Command"/> gets to know when it runs.</summary>
public readonly struct CommandContext
{
    internal CommandContext(Command command, Visual? source, bool isFromProgram, CancellationToken cancellationToken)
        => (Command, Source, IsFromProgram, CancellationToken) = (command, source, isFromProgram, cancellationToken);

    /// <summary>Gets the command.</summary>
    public Command Command { get; }

    /// <summary>Gets the visual that has run it: the button, or the one with the keyboard. It is <see langword="null"/> when code did it without one.</summary>
    public Visual? Source { get; }

    /// <summary>
    /// Gets whether a program has caused this, and not a person: a test, an agent, a timer, or code that comes after an <c>await</c>.
    /// </summary>
    public bool IsFromProgram { get; }

    /// <summary>Gets what <see cref="Command.Cancel"/> cancels.</summary>
    public CancellationToken CancellationToken { get; }
}
