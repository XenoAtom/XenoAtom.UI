// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Mcp.Server;

/// <summary>Finds the applications for <see cref="UITools"/>: on this computer, or on another device.</summary>
public interface IInspectedApps
{
    /// <summary>Lists the running applications.</summary>
    /// <param name="cancellationToken">Ends the call.</param>
    /// <returns>The applications. Each has another <see cref="InspectedAppEntry.Key"/>.</returns>
    Task<IReadOnlyList<InspectedAppEntry>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets what <c>app_list</c> tells after the applications: how one is started here, or which ones run that nobody can look into. By default there is nothing to tell.
    /// </summary>
    /// <param name="hasApps">Whether the list has an application.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    /// <returns>
    /// The text for an agent, or <see langword="null"/>. Without an application it stands in the place of the sentence that says how one is started on a computer with .NET.
    /// </returns>
    Task<string?> GetNoteAsync(bool hasApps, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);

    /// <summary>Connects to an application, or returns the connection that is open.</summary>
    /// <param name="key">The <see cref="InspectedAppEntry.Key"/> of the application.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    /// <returns>The application.</returns>
    /// <exception cref="UIToolException">It is not there, or does not answer.</exception>
    Task<IInspectedApp> ConnectAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets what the applications have written that this source has started, also of those that have ended, in the order in which they have started. For one that
    /// has just ended it waits until the code and the last lines are there. By default there is none.
    /// </summary>
    /// <param name="cancellationToken">Ends the call.</param>
    /// <returns>The outputs.</returns>
    Task<IReadOnlyList<InspectedAppOutput>> GetOutputsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<InspectedAppOutput>>([]);

    /// <summary>Finds what can be started here. By default this is nothing.</summary>
    /// <param name="cancellationToken">Ends the call.</param>
    /// <returns>The projects.</returns>
    IReadOnlyList<StartableProject> FindProjects(CancellationToken cancellationToken = default) => [];
}

/// <summary>A running application that <see cref="UITools"/> can look at, with the key that names it in a call. <see cref="IInspectedApps.ListAsync"/> lists them.</summary>
/// <param name="Key">What names it in a call, such as the number of its process.</param>
/// <param name="Name">Its name.</param>
/// <param name="Description">What helps to know it, or <see langword="null"/> for its program.</param>
/// <param name="Program">The path of its program, with which a test starts it again, or <see langword="null"/> when this is not possible.</param>
/// <param name="Arguments">The arguments of its program, or <see langword="null"/> when nobody knows them.</param>
/// <param name="IsStartedHere">Whether this source has started it. A call that names no app means such a one, and not an app of somebody else.</param>
/// <param name="Offline">How it runs without a window, or <see langword="null"/>.</param>
public sealed record InspectedAppEntry(string Key, string Name, string? Description = null, string? Program = null, IReadOnlyList<string>? Arguments = null, bool IsStartedHere = false, OfflineOptions? Offline = null);

/// <summary>What an application has written to its standard output and its standard error.</summary>
/// <param name="Key">The <see cref="InspectedAppEntry.Key"/> of the application.</param>
/// <param name="Name">Its name.</param>
/// <param name="Text">The last lines, or an empty text.</param>
/// <param name="HasEnded">Whether it has ended.</param>
/// <param name="ExitCode">The code with which it has ended, or <see langword="null"/> while it runs, and when nobody knows the code.</param>
/// <param name="End">A sentence that says how it has ended, such as "It has crashed with SIGSEGV.", or <see langword="null"/> when there is no more to tell than the code.</param>
public sealed record InspectedAppOutput(string Key, string Name, string Text, bool HasEnded = false, int? ExitCode = null, string? End = null);

/// <summary>A project of an application that can be started.</summary>
/// <param name="Path">The path of the project.</param>
/// <param name="HasEndpoint">Whether it uses the package with the endpoint. Without it nobody can see the application.</param>
public sealed record StartableProject(string Path, bool HasEndpoint);

/// <summary>A tool cannot do what an agent has asked for. The message is for the agent, and says what to do next.</summary>
/// <param name="message">The message.</param>
public sealed class UIToolException(string message) : Exception(message);
