// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Model;

/// <summary>The apps of this user on this computer. The system tells when one comes or goes, mostly: it can do so late or never.</summary>
internal sealed class LocalAppSource : IAppSource
{
    private readonly string _folder;
    private readonly FileSystemWatcher? _watcher;

    public LocalAppSource(string folder)
    {
        _folder = folder;
        try
        {
            RunningApp.CreateFolder(folder);
            _watcher = new FileSystemWatcher(folder, "*.json") { NotifyFilter = NotifyFilters.FileName };
            _watcher.Created += OnChanged;
            _watcher.Deleted += OnChanged;
            _watcher.Renamed += OnChanged;
            _watcher.Error += (_, _) => Changed?.Invoke();
            _watcher.EnableRaisingEvents = true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            // Then the list is only read while somebody sees it.
            _watcher?.Dispose();
            _watcher = null;
        }
    }

    public event Action? Changed;

    // The inspector can have an endpoint itself, and looking at itself would never come to rest.
    public IReadOnlyList<RunningApp> Find() => [.. RunningApp.Find(_folder).Where(static app => app.ProcessId != Environment.ProcessId)];

    public async Task<AppLink> ConnectAsync(RunningApp app, CancellationToken cancellationToken)
    {
        var connection = await app.ConnectAsync(cancellationToken).ConfigureAwait(false);
        return new AppLink(connection.GetClient<IInspectedApp>(), connection.Closed, connection);
    }

    public void Dispose() => _watcher?.Dispose();

    private void OnChanged(object sender, FileSystemEventArgs e) => Changed?.Invoke();
}
