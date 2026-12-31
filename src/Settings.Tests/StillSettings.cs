// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using Settings.Model;
using Settings.Sources;

namespace Settings.Tests;

/// <summary>Settings that live on the UI thread alone, for random actions: two runs of the same actions are the same, because no other thread has a part in them.</summary>
internal sealed class StillSettings(TimeProvider timeProvider, params string[] schemas) : ISettingsSource
{
    private readonly List<Group> _groups = [.. schemas.Select(static schema => new Group(SettingsSchema.Parse(schema), schema))];

    public Task<IReadOnlyList<SettingsGroup>> ListAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<SettingsGroup>>([.. _groups.Select(static group => new SettingsGroup(group.Schema.Name))]);

    public Task<string> DescribeAsync(string group, CancellationToken cancellationToken = default) => Task.FromResult(Find(group).Text);

    public async IAsyncEnumerable<SettingsState> WatchAsync(string group, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var item = Find(group);
        while (true)
        {
            var next = item.Changed.Task;
            yield return item.CreateState();
            await next.WaitAsync(cancellationToken);
        }
    }

    public void Refresh()
    {
    }

    public async IAsyncEnumerable<SaveStep> SaveAsync(SaveRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var group = Find(request.Group);
        if (request.View != group.View)
        {
            throw new SettingsException(SettingsFailure.Conflict, "It has changed.");
        }

        var before = (group.Values, group.Passwords);
        group.Passwords = [.. group.Passwords.Union(request.Passwords.Select(static password => password.Path))];
        group.Values = SettingEdits.Apply(group.Schema, group.Values, [.. request.Edits], group.Passwords);
        group.IsTrial = group.Schema.Risk != SettingRisk.None;
        group.Tell();
        if (group.IsTrial)
        {
            group.Confirmed = new TaskCompletionSource();
            yield return new SaveStep(SaveStage.NeedsConfirmation) { Left = TimeSpan.FromSeconds(3) };
            await Task.WhenAny(group.Confirmed.Task, Task.Delay(TimeSpan.FromSeconds(3), timeProvider, cancellationToken));
            cancellationToken.ThrowIfCancellationRequested();
            group.IsTrial = false;
            if (!group.Confirmed.Task.IsCompleted)
            {
                (group.Values, group.Passwords) = before;
                group.Tell();
                yield return new SaveStep(SaveStage.Undone, "Nobody has kept it.");
                yield break;
            }

            group.Tell();
        }

        yield return new SaveStep(SaveStage.Saved);
    }

    public Task ConfirmAsync(string id, CancellationToken cancellationToken = default)
    {
        _groups.Find(static group => group.IsTrial)?.Confirmed.TrySetResult();
        return Task.CompletedTask;
    }

    private Group Find(string name) => _groups.Find(group => group.Schema.Name == name)!;

    private sealed class Group(SettingsSchema schema, string text)
    {
        private int _version = 1;

        public SettingsSchema Schema => schema;

        public string Text => text;

        public string View => $"{_version}";

        public Dictionary<string, string> Values { get; set; } = [];

        public List<string> Passwords { get; set; } = [];

        public bool IsTrial { get; set; }

        public TaskCompletionSource Confirmed { get; set; } = new();

        public TaskCompletionSource Changed { get; private set; } = new();

        public SettingsState CreateState() => new(View, SettingEdits.CreateValues(schema, Values)) { IsTrial = IsTrial };

        public void Tell()
        {
            _version++;
            var changed = Changed;
            Changed = new TaskCompletionSource();
            changed.TrySetResult();
        }
    }
}
