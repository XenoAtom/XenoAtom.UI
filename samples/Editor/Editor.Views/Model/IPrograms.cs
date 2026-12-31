// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Editor.Model;

/// <summary>Runs other programs, such as git. Nobody calls it because a folder was opened, only for something that the user has asked for: what is in a folder can say what a program does there.</summary>
public interface IPrograms
{
    /// <summary>Runs a program and reads all that it writes.</summary>
    /// <param name="call">What runs.</param>
    /// <param name="cancellationToken">Ends the program.</param>
    /// <returns>Its exit code, and its text.</returns>
    /// <exception cref="IOException">It is not there, or does not start.</exception>
    Task<ProgramResult> ReadAsync(ProgramCall call, CancellationToken cancellationToken = default);

    /// <summary>Runs a program and gives each line as it comes.</summary>
    /// <param name="call">What runs.</param>
    /// <param name="onLine">Takes a line. It is called on any thread, and never twice at the same time.</param>
    /// <param name="cancellationToken">Ends the program, and all that it has started.</param>
    /// <returns>Its exit code.</returns>
    /// <exception cref="IOException">It is not there, or does not start.</exception>
    Task<int> RunAsync(ProgramCall call, Action<string> onLine, CancellationToken cancellationToken = default);
}

/// <summary>A program that runs. There is no shell between, so a name with a space or a quote is only a name.</summary>
/// <param name="Name">The name of the program, without a path.</param>
/// <param name="Arguments">What it gets.</param>
/// <param name="Folder">Where it runs.</param>
public sealed record ProgramCall(string Name, IReadOnlyList<string> Arguments, string Folder)
{
    /// <summary>Gets what is different in its environment. <see langword="null"/> takes something away.</summary>
    public IReadOnlyDictionary<string, string?> Environment { get; init; } = new Dictionary<string, string?>();
}

/// <summary>What a program has written.</summary>
/// <param name="ExitCode">Its exit code, 0 when all was right.</param>
/// <param name="Text">What it has written.</param>
/// <param name="Error">What it has written about faults.</param>
public readonly record struct ProgramResult(int ExitCode, string Text, string Error);
