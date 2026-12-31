// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using Settings.Model;

namespace Settings.Sources;

/// <summary>The groups of several sources in one view, such as the files of this computer and a machine in the network.</summary>
public sealed class SeveralSettings : ISettingsSource
{
    private readonly ISettingsSource[] _sources;
    private readonly ConcurrentDictionary<string, ISettingsSource> _owners = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, ISettingsSource> _changes = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="SeveralSettings"/> class.</summary>
    /// <param name="sources">The sources. Each group is in one of them.</param>
    public SeveralSettings(params ReadOnlySpan<ISettingsSource> sources) => _sources = sources.ToArray();

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SettingsGroup>> ListAsync(CancellationToken cancellationToken = default)
    {
        var all = new List<SettingsGroup>();
        foreach (var source in _sources)
        {
            foreach (var group in await source.ListAsync(cancellationToken).ConfigureAwait(false))
            {
                if (_owners.GetOrAdd(group.Name, source) == source)
                {
                    all.Add(group);
                }
            }
        }

        return all;
    }

    /// <inheritdoc/>
    public Task<string> DescribeAsync(string group, CancellationToken cancellationToken = default) => Find(group).DescribeAsync(group, cancellationToken);

    /// <inheritdoc/>
    public IAsyncEnumerable<SettingsState> WatchAsync(string group, CancellationToken cancellationToken = default) => Find(group).WatchAsync(group, cancellationToken);

    /// <inheritdoc/>
    public void Refresh()
    {
        foreach (var source in _sources)
        {
            source.Refresh();
        }
    }

    /// <inheritdoc/>
    public IAsyncEnumerable<SaveStep> SaveAsync(SaveRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var source = Find(request.Group);
        _changes[request.Id] = source;
        return source.SaveAsync(request, cancellationToken);
    }

    /// <inheritdoc/>
    public Task ConfirmAsync(string id, CancellationToken cancellationToken = default) => _changes.TryGetValue(id, out var source) ? source.ConfirmAsync(id, cancellationToken) : Task.CompletedTask;

    private ISettingsSource Find(string group) => _owners.GetValueOrDefault(group) ?? throw new SettingsException(SettingsFailure.Failed, $"There is no group {group}.");
}
