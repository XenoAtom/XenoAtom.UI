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
    Task<IReadOnlyList<InspectedAppEntry>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Connects to an application, or returns the connection that is open.</summary>
    /// <param name="key">The <see cref="InspectedAppEntry.Key"/> of the application.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    /// <returns>The application.</returns>
    /// <exception cref="UIToolException">It is not there, or does not answer.</exception>
    Task<IInspectedApp> ConnectAsync(string key, CancellationToken cancellationToken);
}

/// <summary>A running application.</summary>
/// <param name="Key">What names it in a call, such as the number of its process.</param>
/// <param name="Name">Its name.</param>
/// <param name="Description">What helps to know it, such as its program.</param>
public sealed record InspectedAppEntry(string Key, string Name, string? Description = null);

/// <summary>A tool cannot do what an agent has asked for. The message is for the agent, and says what to do next.</summary>
/// <param name="message">The message.</param>
public sealed class UIToolException(string message) : Exception(message);
