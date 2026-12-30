// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using SystemApp.Model;
using XenoAtom.UI.Controls;

namespace SystemApp.Sources;

/// <summary>A machine that is only played. It has services as an operating system has them, and nothing that somebody does there reaches the computer.</summary>
public sealed class PracticeSource : ISystemSource
{
    private const long MiB = 1L << 20;
    private const long GiB = 1L << 30;

    private static readonly (string Name, string Summary, double Memory)[] s_services =
    [
        ("melody.display", "Windows and screens", 14.2), ("melody.audio", "Sound", 10.8), ("melody.network", "Wi-Fi, Ethernet and names", 26.1), ("melody.packages", "Installs and updates programs", 22.6),
        ("melody.input", "Keyboards, mice and pens", 9.4), ("melody.time", "The clock", 7.9), ("melody.bluetooth", "Devices nearby", 6.4), ("melody.printing", "Printers", 11.3),
        ("melody.session", "Who has signed in", 12), ("melody.search", "Finds files and what is in them", 18.3), ("melody.clipboard", "What was copied", 6.1), ("melody.power", "Battery and sleep", 5.8),
        ("melody.sensors", "Light and position", 7.2), ("melody.files", "Disks and folders", 15.5),
    ];

    private readonly Lock _lock = new();
    private readonly TimeProvider _time;
    private readonly DateTimeOffset _begin;
    private readonly List<Service> _services = [];
    private readonly List<Service> _removed = [];
    private readonly List<EntryMessage> _messages = [];
    private int _nextId = 200;

    /// <summary>Initializes a new instance of the <see cref="PracticeSource"/> class.</summary>
    /// <param name="time">The clock.</param>
    /// <param name="more">How many services it has beside the 14 with a name.</param>
    public PracticeSource(TimeProvider time, int more = 34)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentOutOfRangeException.ThrowIfNegative(more);
        _time = time;
        _begin = time.GetLocalNow();
        foreach (var (name, summary, memory) in s_services)
        {
            _services.Add(new Service(_services.Count, name, summary, (long)(memory * MiB)));
        }

        for (var i = 0; i < more; i++)
        {
            _services.Add(new Service(_services.Count, $"driver.{i + 1:00}", "A device", (2 + (i * 7 % 5)) * MiB));
        }

        foreach (var service in _services)
        {
            Run(service, _begin - TimeSpan.FromHours(103) + TimeSpan.FromSeconds(service.Index));
        }

        Stop(Find("melody.bluetooth"), EntryState.Stopped);
        Stop(Find("melody.printing"), EntryState.Failed);
        _messages.Add(new EntryMessage(Find("melody.printing").Key, LogSeverity.Error, "Stopped after 3 tries: no printer answers."));
        _messages.Add(new EntryMessage(Find("melody.network").Key, LogSeverity.Info, "The network \"Studio\" is there."));
    }

    /// <inheritdoc/>
    public string Name => "CEDAR";

    /// <inheritdoc/>
    public bool HasServices => true;

    /// <inheritdoc/>
    public TimeSpan Interval => TimeSpan.FromSeconds(1);

    /// <summary>Gets or sets whether the machine does not answer.</summary>
    public bool IsAway { get; set; }

    /// <summary>Gets how often somebody has asked for a snapshot.</summary>
    public int ReadCount { get; private set; }

    /// <summary>Gets what somebody did, the oldest first.</summary>
    public List<(string Name, RunKey? Run, EntryActions Action, ActionResult Result)> Done { get; } = [];

    /// <inheritdoc/>
    public ValueTask<SystemSnapshot> ReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_lock)
        {
            ReadCount++;
            ThrowIfAway();
            var now = _time.GetLocalNow();
            var seconds = (now - _begin).TotalSeconds;
            var entries = ImmutableArray.CreateBuilder<EntrySample>(_services.Count);
            var (load, memory) = (0.0, 0L);
            foreach (var service in _services)
            {
                if (service.State == EntryState.Changing && now >= service.ReadyAt)
                {
                    service.State = EntryState.Running;
                    _messages.Add(new EntryMessage(service.Key, LogSeverity.Info, "Ready."));
                }

                var sample = service.Measure(seconds);
                load += double.IsNaN(sample.Load) ? 0 : sample.Load;
                memory += sample.Memory;
                entries.Add(sample);
            }

            var snapshot = new SystemSnapshot
            {
                Load = Math.Min(100, load),
                MemoryUsed = (3 * GiB) + memory,
                MemoryTotal = 16 * GiB,
                Entries = entries.DrainToImmutable(),
                Disks = [new DiskSample("System", 212 * GiB, 500 * GiB), new DiskSample("Studio", 1720 * GiB, 2000 * GiB), new DiskSample("Archive", 3890 * GiB, 4000 * GiB)],
                Messages = [.. _messages],
            };
            _messages.Clear();
            return new ValueTask<SystemSnapshot>(snapshot);
        }
    }

    /// <inheritdoc/>
    public ValueTask<ActionResult> ActAsync(EntryKey key, RunKey? run, EntryActions action, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_lock)
        {
            ThrowIfAway();
            var service = _services.Find(service => service.Key == key);
            var result = service is null ? ActionResult.Gone : Act(service, run, action);
            Done.Add((service?.Name ?? "", run, action, result));
            return new ValueTask<ActionResult>(result);
        }
    }

    /// <summary>Lets a service start again without the user, so that it is another run.</summary>
    /// <param name="name">Its name.</param>
    public void Restart(string name)
    {
        lock (_lock)
        {
            Run(Find(name), _time.GetLocalNow());
        }
    }

    /// <summary>Takes a service away.</summary>
    /// <param name="name">Its name.</param>
    public void Remove(string name)
    {
        lock (_lock)
        {
            _removed.Add(Find(name));
            _services.Remove(_removed[^1]);
        }
    }

    /// <summary>Brings a service back, as another run.</summary>
    /// <param name="name">Its name.</param>
    public void Return(string name)
    {
        lock (_lock)
        {
            var service = _removed.Find(service => service.Name == name) ?? throw new ArgumentException($"No service with the name {name} has gone.", nameof(name));
            _removed.Remove(service);
            _services.Add(service);
            Run(service, _time.GetLocalNow());
        }
    }

    private ActionResult Act(Service service, RunKey? run, EntryActions action)
    {
        if (action == EntryActions.Start)
        {
            if (service.Run is not null)
            {
                return ActionResult.Replaced;
            }

            Run(service, _time.GetLocalNow());
            service.State = EntryState.Changing;
            service.ReadyAt = _time.GetLocalNow() + TimeSpan.FromSeconds(3);
            return ActionResult.Done;
        }

        if (service.Run is null)
        {
            return ActionResult.Gone;
        }

        if (service.Run != run)
        {
            return ActionResult.Replaced;
        }

        if (service.IsNeeded)
        {
            return ActionResult.Refused;
        }

        Stop(service, EntryState.Stopped);
        return ActionResult.Done;
    }

    private void ThrowIfAway()
    {
        if (IsAway)
        {
            throw new IOException("The machine is not in the network.");
        }
    }

    private Service Find(string name) => _services.Find(service => service.Name == name) ?? throw new ArgumentException($"No service has the name {name}.", nameof(name));

    private void Run(Service service, DateTimeOffset started) => (service.Run, service.State) = (new RunKey(_nextId++, started), EntryState.Running);

    private static void Stop(Service service, EntryState state) => (service.Run, service.State) = (null, state);

    private sealed class Service(int index, string name, string summary, long memory)
    {
        public int Index { get; } = index;

        public string Name { get; } = name;

        public EntryKey Key { get; } = new(name, default);

        public RunKey? Run { get; set; }

        public EntryState State { get; set; }

        public DateTimeOffset ReadyAt { get; set; }

        /// <summary>Gets whether nothing works without it.</summary>
        public bool IsNeeded => Name is "melody.display" or "melody.session";

        public EntrySample Measure(double seconds)
        {
            // Three waves whose lengths do not fit together, so the curve does not repeat for hours.
            var wave = Math.Sin((seconds / 7) + Index) + (.6 * Math.Sin((seconds / 2.3) + (Index * 1.7))) + (.4 * Math.Sin((seconds / 19) + (Index * .3)));
            return new EntrySample(Key, Name)
            {
                Summary = summary,
                State = State,
                Run = Run,
                Load = Run is null ? double.NaN : Math.Max(0, (Index < 14 ? .8 : .1) * (1 + (.45 * wave))),
                Memory = Run is null ? 0 : memory + (long)(wave * memory / 60),
                Actions = Run is null ? EntryActions.Start : IsNeeded ? EntryActions.None : EntryActions.Stop | EntryActions.ForceStop,
            };
        }
    }
}
