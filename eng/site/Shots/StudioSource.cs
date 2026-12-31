// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using SystemApp.Model;
using XenoAtom.UI.Controls;

namespace Shots;

/// <summary>A played machine of a small studio, whose services have different work: a film that is rendered, a site that people visit, a backup.</summary>
internal sealed class StudioSource(TimeProvider time) : ISystemSource
{
    private const long MiB = 1L << 20;
    private const long GiB = 1L << 30;

    // The usual load in percent, how much it moves, how fast, and the memory in MiB.
    private static readonly (string Name, string Summary, double Load, double Swing, double Pace, double Memory, EntryState State)[] s_services =
    [
        ("render.farm", "Renders the film, frame by frame", 21, .5, 5.2, 2840, EntryState.Running),
        ("web.shop", "The shop that customers visit", 6.4, .9, 3.1, 412, EntryState.Running),
        ("database", "Orders, customers and stock", 4.8, .6, 4.3, 1360, EntryState.Running),
        ("search.index", "Finds products and pages", 3.1, .8, 2.7, 684, EntryState.Running),
        ("thumbnails", "Small pictures of new photos", 5.6, 1.1, 6.4, 238, EntryState.Running),
        ("backup.nightly", "Copies the disks at night", 0, 0, 1, 0, EntryState.Stopped),
        ("mail.queue", "Sends what is written", .9, .7, 2.2, 74, EntryState.Running),
        ("printer.hall", "The large printer downstairs", 0, 0, 1, 0, EntryState.Failed),
        ("audio.mixer", "Eight channels in the studio", 2.6, .5, 1.9, 156, EntryState.Running),
        ("time.sync", "Keeps the clock right", .1, .4, 7, 6.2, EntryState.Running),
        ("metrics", "Counts and measures", 1.2, .5, 3.7, 92, EntryState.Running),
        ("cache", "Answers that were asked before", 1.7, .8, 2.4, 520, EntryState.Running),
        ("auth", "Who may sign in", .6, .6, 3.3, 48, EntryState.Running),
        ("video.encode", "Films for the website", 7.8, .7, 8.1, 910, EntryState.Running),
        ("webhooks", "Tells other systems", .4, .9, 2.9, 38, EntryState.Running),
        ("calendar", "Rooms and meetings", .2, .5, 4.9, 27, EntryState.Running),
        ("sensors", "Warmth and light in the hall", .3, .6, 5.5, 14, EntryState.Running),
        ("logs.archive", "Packs old logs", .8, 1, 6.9, 66, EntryState.Running),
    ];

    private readonly DateTimeOffset _begin = time.GetLocalNow();
    private readonly Dictionary<string, DateTimeOffset> _started = [];
    private bool _hasSpoken;

    public string Name => "STUDIO";

    public bool HasServices => true;

    public TimeSpan Interval => TimeSpan.FromSeconds(1);

    public ValueTask<SystemSnapshot> ReadAsync(CancellationToken cancellationToken = default)
    {
        var seconds = (time.GetLocalNow() - _begin).TotalSeconds;
        var entries = ImmutableArray.CreateBuilder<EntrySample>(s_services.Length);
        for (var i = 0; i < s_services.Length; i++)
        {
            var (name, summary, usual, swing, pace, memory, state) = s_services[i];
            var isStarted = _started.TryGetValue(name, out var start);
            if (isStarted)
            {
                (usual, memory, state) = (.8, 58, EntryState.Running);
            }

            var isRunning = state == EntryState.Running;
            var wave = (Math.Sin((seconds / pace) + i) + (.6 * Math.Sin((seconds / (pace * .37)) + (i * 1.7))) + (.4 * Math.Sin((seconds / (pace * 3.1)) + (i * .3)))) / 2;
            entries.Add(new EntrySample(new EntryKey(name, default), name)
            {
                Summary = summary,
                State = state,
                Run = isRunning ? new RunKey(310 + (i * 7), isStarted ? start : _begin - TimeSpan.FromHours(3 + (i * 17 % 90)) - TimeSpan.FromMinutes(i * 13)) : null,
                Load = isRunning ? Math.Max(.05, usual * (1 + (swing * wave))) : double.NaN,
                Memory = (long)(memory * MiB * (1 + (.03 * wave))),
                Actions = isRunning ? EntryActions.Stop | EntryActions.ForceStop : EntryActions.Start,
            });
        }

        ImmutableArray<EntryMessage> messages = _hasSpoken ? [] :
        [
            new EntryMessage(new EntryKey("printer.hall", default), LogSeverity.Error, "Stopped after 3 tries: no paper in tray 2."),
            new EntryMessage(new EntryKey("web.shop", default), LogSeverity.Info, "Ready."),
        ];
        _hasSpoken = true;
        return new ValueTask<SystemSnapshot>(new SystemSnapshot
        {
            Load = entries.Where(static entry => !double.IsNaN(entry.Load)).Sum(static entry => entry.Load),
            MemoryUsed = (4 * GiB) + entries.Sum(static entry => entry.Memory),
            MemoryTotal = 32 * GiB,
            Entries = entries.DrainToImmutable(),
            Disks = [new DiskSample("System", 212 * GiB, 500 * GiB), new DiskSample("Films", 1720 * GiB, 2000 * GiB), new DiskSample("Archive", 3890 * GiB, 4000 * GiB)],
            Messages = messages,
        });
    }

    public ValueTask<ActionResult> ActAsync(EntryKey key, RunKey? run, EntryActions action, CancellationToken cancellationToken = default)
    {
        if (action != EntryActions.Start)
        {
            return new ValueTask<ActionResult>(ActionResult.Refused);
        }

        _started[key.Service!] = time.GetLocalNow();
        return new ValueTask<ActionResult>(ActionResult.Done);
    }
}
