// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Settings.Model;

namespace Settings.Sources;

/// <summary>A machine that exists only in memory. It answers slowly, tries dangerous values first, refuses, loses the connection and has other users, as a real one does.</summary>
/// <remarks>All times come from the clock, so a test decides what happens when. It can be used from each thread.</remarks>
public sealed class PracticeSettings : ISettingsSource
{
    private readonly Lock _lock = new();
    private readonly TimeProvider _timeProvider;
    private readonly List<Group> _groups = [];
    private readonly Dictionary<string, Change> _changes = new(StringComparer.Ordinal);
    private int _requestCount;

    /// <summary>Initializes a new instance of the <see cref="PracticeSettings"/> class.</summary>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="section">To what the groups belong, or <see langword="null"/>.</param>
    /// <param name="schemas">The JSON Schema of each group.</param>
    public PracticeSettings(TimeProvider timeProvider, string? section, params ReadOnlySpan<string> schemas)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        _timeProvider = timeProvider;
        foreach (var schema in schemas)
        {
            _groups.Add(new Group(SettingsSchema.Parse(schema), schema, section));
        }
    }

    /// <summary>Gets or sets how long each answer takes.</summary>
    public TimeSpan Latency { get; set; }

    /// <summary>Gets or sets how long somebody has to keep values that can cut the connection or the picture.</summary>
    public TimeSpan TrialTime { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Gets or sets what goes wrong with the next request to save. It happens once.</summary>
    public SettingsException? NextFailure { get; set; }

    /// <summary>Gets or sets whether the connection is lost after the machine has got the next change, and before its answer.</summary>
    public bool LosesNextAnswer { get; set; }

    /// <summary>Gets or sets whether the machine tells nobody of new values, as when the connection is about to break.</summary>
    public bool StopsTelling { get; set; }

    /// <summary>Gets or sets a rule that only the machine knows, for the values of a group after a change.</summary>
    public Func<string, Func<string, string?>, IEnumerable<SettingProblem>>? Check { get; set; }

    /// <summary>Gets how many changes have really happened.</summary>
    public int ChangeCount { get; private set; }

    /// <summary>Gets how many requests to save have come, also those that wait for the latency.</summary>
    public int RequestCount => Volatile.Read(ref _requestCount);

    /// <summary>Gets how many streams of values are open.</summary>
    public int WatcherCount
    {
        get
        {
            lock (_lock)
            {
                return _groups.Sum(static group => group.Watchers.Count);
            }
        }
    }

    /// <summary>Makes the machine for practice of the app.</summary>
    /// <param name="timeProvider">The clock.</param>
    /// <returns>The machine.</returns>
    public static PracticeSettings CreateMachine(TimeProvider timeProvider)
    {
        var machine = new PracticeSettings(timeProvider, "Practice machine", Schemas.Read("practice.machine"), Schemas.Read("practice.network"), Schemas.Read("practice.display"), Schemas.Read("practice.backup"))
        {
            Latency = TimeSpan.FromMilliseconds(300),
            Check = CheckMachine,
        };
        machine.ChangeElsewhere("practice.network", new SettingEdit("nameServers", SettingEditKind.Set, """["192.168.1.1"]"""), new SettingEdit("cards/52:54:00:12:34:56", SettingEditKind.Set, """{"address":"10.0.0.2/24","isOn":true}"""));
        return machine;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SettingsGroup>> ListAsync(CancellationToken cancellationToken = default)
    {
        await DelayAsync(cancellationToken).ConfigureAwait(false);
        return [.. _groups.Select(static group => new SettingsGroup(group.Schema.Name, group.Section))];
    }

    /// <inheritdoc/>
    public async Task<string> DescribeAsync(string group, CancellationToken cancellationToken = default)
    {
        await DelayAsync(cancellationToken).ConfigureAwait(false);
        return Find(group).Text;
    }

    /// <inheritdoc/>
    public void Refresh()
    {
        // Each change in the memory is told.
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<SettingsState> WatchAsync(string group, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await DelayAsync(cancellationToken).ConfigureAwait(false);
        var channel = Channel.CreateBounded<SettingsState>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });
        var place = Find(group);
        lock (_lock)
        {
            place.Watchers.Add(channel.Writer);
            channel.Writer.TryWrite(place.CreateState());
        }

        try
        {
            await foreach (var state in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                yield return state;
            }
        }
        finally
        {
            lock (_lock)
            {
                place.Watchers.Remove(channel.Writer);
            }
        }
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<SaveStep> SaveAsync(SaveRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var delay = DelayAsync(cancellationToken);
        Interlocked.Increment(ref _requestCount);
        await delay.ConfigureAwait(false);
        Change change;
        lock (_lock)
        {
            if (NextFailure is { } failure)
            {
                NextFailure = null;
                throw failure;
            }

            // Who asks again with the same id gets the answer of the first time.
            if (!_changes.TryGetValue(request.Id, out change!))
            {
                change = Begin(request);
                _changes.Add(request.Id, change);
            }

            if (LosesNextAnswer)
            {
                LosesNextAnswer = false;
                throw new SettingsException(SettingsFailure.Lost, "The machine does not answer.");
            }
        }

        while (true)
        {
            SaveStep step;
            Task next;
            lock (_lock)
            {
                step = change.GetStep(_timeProvider.GetTimestamp(), _timeProvider);
                next = change.Changed.Task;
            }

            yield return step;
            if (step.Stage != SaveStage.NeedsConfirmation)
            {
                yield break;
            }

            // The time that is left is told once in a second.
            await Task.WhenAny(next, Task.Delay(TimeSpan.FromSeconds(1), _timeProvider, cancellationToken)).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    /// <inheritdoc/>
    public async Task ConfirmAsync(string id, CancellationToken cancellationToken = default)
    {
        await DelayAsync(cancellationToken).ConfigureAwait(false);
        lock (_lock)
        {
            if (_changes.GetValueOrDefault(id) is { IsTrial: true } change)
            {
                change.Finish(new SaveStep(SaveStage.Saved));
                change.Group.Trial = null;
                Tell(change.Group);
            }
        }
    }

    /// <summary>Changes the machine as another user does, at once.</summary>
    /// <param name="group">The name of the group.</param>
    /// <param name="edits">The changes.</param>
    public void ChangeElsewhere(string group, params ReadOnlySpan<SettingEdit> edits)
    {
        lock (_lock)
        {
            var place = Find(group);
            place.Values = place.Apply(edits, []);
            Tell(place);
        }
    }

    /// <summary>Changes what a state says beside the values, such as a notice.</summary>
    /// <param name="group">The name of the group.</param>
    /// <param name="change">Makes the new state.</param>
    public void ChangeState(string group, Func<SettingsState, SettingsState> change)
    {
        lock (_lock)
        {
            var place = Find(group);
            place.Adjust = change;
            Tell(place);
        }
    }

    /// <summary>Gets a value of the machine.</summary>
    /// <param name="group">The name of the group.</param>
    /// <param name="path">The setting.</param>
    /// <returns>The value in JSON, or <see langword="null"/>.</returns>
    public string? GetValue(string group, string path)
    {
        lock (_lock)
        {
            return Find(group).CreateState().Values.FirstOrDefault(value => value.Path == path)?.Value;
        }
    }

    /// <summary>Gets the name of the present state of a group.</summary>
    /// <param name="group">The name of the group.</param>
    /// <returns><see cref="SettingsState.View"/>.</returns>
    public string GetView(string group)
    {
        lock (_lock)
        {
            return Find(group).View;
        }
    }

    /// <summary>Ends all streams, as when the connection is lost.</summary>
    public void Disconnect()
    {
        lock (_lock)
        {
            foreach (var group in _groups)
            {
                foreach (var watcher in group.Watchers)
                {
                    watcher.TryComplete(new SettingsException(SettingsFailure.Lost, "The machine does not answer."));
                }
            }
        }
    }

    private static IEnumerable<SettingProblem> CheckMachine(string group, Func<string, string?> get)
    {
        // The rule of a real network: the way out has to be in the own network.
        if (group == "practice.network" && SettingJson.ReadText(get("gateway")) is { } gateway && SettingJson.ReadText(get("address")) is { } address
            && System.Net.IPNetwork.TryParse(MaskAddress(address), out var network) && !network.Contains(System.Net.IPAddress.Parse(gateway)))
        {
            yield return new SettingProblem("gateway", $"Use an address in the network {network}.");
        }

        static string MaskAddress(string text)
        {
            var parts = text.Split('/');
            var bytes = System.Net.IPAddress.Parse(parts[0]).GetAddressBytes();
            var length = int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
            for (var i = 0; i < bytes.Length; i++)
            {
                bytes[i] &= (byte)(0xFF00 >> Math.Clamp(length - (i * 8), 0, 8));
            }

            return $"{new System.Net.IPAddress(bytes)}/{length}";
        }
    }

    private Change Begin(SaveRequest request)
    {
        var group = Find(request.Group);
        if (group.Trial is not null)
        {
            throw new SettingsException(SettingsFailure.Busy, "Other settings of this group are tried now.");
        }

        if (group.View != request.View)
        {
            throw new SettingsException(SettingsFailure.Conflict, "Somebody else has changed the settings.");
        }

        var change = new Change(group);
        var values = group.Apply([.. request.Edits], request.Passwords);
        var problems = Check?.Invoke(group.Schema.Name, path => values.GetValueOrDefault(path) ?? group.GetDefault(path)).ToArray() ?? [];
        if (problems.Length > 0)
        {
            change.Finish(new SaveStep(SaveStage.Refused) { Problems = problems });
            return change;
        }

        ChangeCount++;
        if (group.Schema.Risk == SettingRisk.None)
        {
            group.Values = values;
            change.Finish(new SaveStep(SaveStage.Saved));
        }
        else
        {
            change.Old = group.Values;
            change.End = _timeProvider.GetTimestamp() + (long)(TrialTime.TotalSeconds * _timeProvider.TimestampFrequency);
            change.IsTrial = true;
            group.Trial = change;
            group.Values = values;
            _ = UndoLaterAsync(change);
        }

        Tell(group);
        return change;
    }

    private async Task UndoLaterAsync(Change change)
    {
        await Task.Delay(TrialTime, _timeProvider).ConfigureAwait(false);
        lock (_lock)
        {
            if (change.IsTrial)
            {
                change.Group.Values = change.Old!;
                change.Group.Trial = null;
                change.Finish(new SaveStep(SaveStage.Undone, "Nobody has kept the new ones."));
                Tell(change.Group);
            }
        }
    }

    private void Tell(Group group)
    {
        group.Version++;
        if (StopsTelling)
        {
            return;
        }

        var state = group.CreateState();
        foreach (var watcher in group.Watchers)
        {
            watcher.TryWrite(state);
        }
    }

    private Group Find(string name) => _groups.Find(group => group.Schema.Name == name) ?? throw new SettingsException(SettingsFailure.Failed, $"There is no group {name}.");

    private Task DelayAsync(CancellationToken cancellationToken) => Latency > TimeSpan.Zero ? Task.Delay(Latency, _timeProvider, cancellationToken) : Task.CompletedTask;

    /// <summary>A change that was asked for.</summary>
    private sealed class Change(Group group)
    {
        private SaveStep? _result;

        public Group Group { get; } = group;

        public Dictionary<string, string>? Old { get; set; }

        public long End { get; set; }

        public bool IsTrial { get; set; }

        public TaskCompletionSource Changed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Finish(SaveStep result)
        {
            (_result, IsTrial) = (result, false);
            Changed.TrySetResult();
        }

        public SaveStep GetStep(long now, TimeProvider timeProvider)
            => _result ?? new SaveStep(SaveStage.NeedsConfirmation) { Left = now >= End ? TimeSpan.Zero : timeProvider.GetElapsedTime(now, End) };
    }

    /// <summary>A group with the values that were set. A value that is not there is the default.</summary>
    private sealed class Group(SettingsSchema schema, string text, string? section)
    {
        public SettingsSchema Schema { get; } = schema;

        public string Text { get; } = text;

        public string? Section { get; } = section;

        public Dictionary<string, string> Values { get; set; } = new(StringComparer.Ordinal);

        public Change? Trial { get; set; }

        public int Version { get; set; } = 1;

        public string View => $"{Version}";

        public Func<SettingsState, SettingsState>? Adjust { get; set; }

        public List<ChannelWriter<SettingsState>> Watchers { get; } = [];

        public string? GetDefault(string path) => Schema.Root.Members.FirstOrDefault(node => node.Name == path)?.Default;

        public Dictionary<string, string> Apply(ReadOnlySpan<SettingEdit> edits, IReadOnlyList<SettingPassword> passwords)
            => SettingEdits.Apply(Schema, Values, edits, [.. passwords.Select(static password => password.Path)]);

        public SettingsState CreateState()
        {
            var state = new SettingsState(View, SettingEdits.CreateValues(Schema, Values)) { IsTrial = Trial is not null };
            return Adjust?.Invoke(state) ?? state;
        }
    }
}
