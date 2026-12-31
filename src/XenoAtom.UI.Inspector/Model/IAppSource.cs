// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.JsonRpc;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Model;

/// <summary>The apps that run, and the way to them. A test has some of its own.</summary>
internal interface IAppSource : IDisposable
{
    /// <summary>Called from any thread when another app runs or one has ended. The system can lose this, so who waits for an app looks again by itself.</summary>
    event Action? Changed;

    /// <summary>Finds the apps that run now. It reads files, so call it outside of the UI thread.</summary>
    IReadOnlyList<RunningApp> Find();

    /// <summary>Connects to an app.</summary>
    /// <exception cref="IOException">It takes no connection.</exception>
    /// <exception cref="JsonRpcException">It does not answer.</exception>
    Task<AppLink> ConnectAsync(RunningApp app, CancellationToken cancellationToken);
}

/// <summary>An open connection.</summary>
/// <param name="App">What answers.</param>
/// <param name="Closed">Is canceled when the connection has closed, whoever has closed it.</param>
/// <param name="Connection">Closes it.</param>
internal sealed record AppLink(IInspectedApp App, CancellationToken Closed, IAsyncDisposable Connection);
