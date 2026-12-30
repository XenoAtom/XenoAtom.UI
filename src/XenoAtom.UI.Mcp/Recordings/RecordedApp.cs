// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Model;

/// <summary>Answers from a <see cref="Recording"/> what an app would. So the window is the same for both.</summary>
internal sealed class RecordedApp : IInspectedApp, IAsyncDisposable
{
    private readonly Recording _recording;
    private readonly Dictionary<int, RecordedNode> _nodes;
    private readonly ILookup<int, RecordedNode> _children;
    private readonly CancellationTokenSource _closed = new();

    public RecordedApp(Recording recording)
    {
        _recording = recording;
        _nodes = recording.Nodes.ToDictionary(static node => node.Number);
        _children = recording.Nodes.ToLookup(static node => node.Parent);
        App = new RunningApp(Guid.NewGuid().ToString("N"), recording.App, 0, default, "");
    }

    /// <summary>Gets what names it in the window.</summary>
    public RunningApp App { get; }

    /// <summary>Gets the windows whose frames it has.</summary>
    public IEnumerable<string> FrameWindows => _recording.Frames.Select(static frames => frames.Window);

    public AppLink Connect() => new(this, _closed.Token, this);

    public ValueTask DisposeAsync()
    {
        _closed.Cancel();
        return default;
    }

    public Task<AppInfo> GetInfoAsync(CancellationToken cancellationToken = default) => Task.FromResult(new AppInfo(App.Instance, App.Name, 0, IsReadOnly: true, int.MaxValue));

    public Task<NodePage> GetTreeAsync(TreeQuery query, CancellationToken cancellationToken = default)
    {
        // A window comes with those of its nodes whose way is open.
        var open = query.Open?.ToHashSet();
        var revealed = query.Reveal is null ? null : Find(query.Reveal);
        for (var node = revealed; node is not null; node = _nodes.GetValueOrDefault(node.Parent))
        {
            open?.Add(node.Parent);
        }

        var nodes = new List<NodeInfo>();
        if (query.Root is null)
        {
            AddChildren(0);
        }
        else
        {
            Add(Find(query.Root));
        }

        return Task.FromResult(new NodePage(0, "", nodes, nodes.Count, 0, _recording.Windows, revealed?.Number.ToString(CultureInfo.InvariantCulture)));

        void AddChildren(int parent)
        {
            foreach (var node in _children[parent])
            {
                Add(node);
            }
        }

        // The file cannot be deeper than calls can go.
        void Add(RecordedNode node)
        {
            var isOpen = open?.Contains(node.Number) != false;
            nodes.Add(Create(node, isCut: !isOpen && _children.Contains(node.Number)));
            if (isOpen)
            {
                AddChildren(node.Number);
            }
        }
    }

    public Task<DetailPage> GetDetailsAsync(DetailQuery query, CancellationToken cancellationToken = default)
    {
        var node = Find(query.Node);
        return Task.FromResult(new DetailPage(0, Create(node, isCut: false), node.Type, double.NaN, double.NaN, node.Bounds, "", [], [], 0));
    }

    public async IAsyncEnumerable<AppState> WatchAsync(WatchRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        yield return new AppState(_recording.Windows, _recording.Changes is [.., var last] ? last.Number : 0, _recording.Messages.Count);
        await Task.Delay(Timeout.Infinite, cancellationToken);
    }

    public Task<FramePage> GetFramesAsync(FrameQuery query, CancellationToken cancellationToken = default)
    {
        var frames = _recording.Frames.FirstOrDefault(other => other.Window == query.Window);
        return Task.FromResult(frames is null || query.Frames > 0 ? new FramePage(0, [], [], [], [], 1, 1, 1, 1) : new FramePage(0, frames.Scenes, frames.Frames, frames.GpuTimes, frames.ShownTimes, 1, 1, 1, 1));
    }

    public Task<ChangePage> GetChangesAsync(ChangeQuery query, CancellationToken cancellationToken = default)
        => Task.FromResult(new ChangePage(query.Window is { } window ? FrameCauses.Select(_recording.Changes, window, query.Scene) : _recording.Changes, 0));

    public Task<Explanation> GetMessagesAsync(CancellationToken cancellationToken = default) => Task.FromResult(new Explanation(_recording.Messages));

    public Task<Explanation> ExplainAsync(ExplainQuery query, CancellationToken cancellationToken = default) => Task.FromResult(new Explanation([]));

    public Task<PickResult> PickAsync(PickRequest request, CancellationToken cancellationToken = default) => Refuse<PickResult>();

    public IAsyncEnumerable<CapturePart> CaptureAsync(CaptureRequest request, CancellationToken cancellationToken = default) => throw CreateRefused();

    public Task<ActResult> ActAsync(ActRequest request, CancellationToken cancellationToken = default) => Refuse<ActResult>();

    public Task<ActResult> InputAsync(InputRequest request, CancellationToken cancellationToken = default) => Refuse<ActResult>();

    public Task<ActResult> SetPropertyAsync(PropertyRequest request, CancellationToken cancellationToken = default) => Refuse<ActResult>();

    public Task<WaitResult> WaitAsync(WaitQuery query, CancellationToken cancellationToken = default) => Refuse<WaitResult>();

    public Task<Explanation> LookAsync(LookRequest request, CancellationToken cancellationToken = default) => Refuse<Explanation>();

    public Task<ProbeResult> ProbeAsync(ProbeRequest request, CancellationToken cancellationToken = default) => Refuse<ProbeResult>();

    private static Task<T> Refuse<T>() => Task.FromException<T>(CreateRefused());

    private static JsonRpcException CreateRefused() => new(InspectedAppErrors.Refused, "A recording cannot do this.");

    private static NodeInfo Create(RecordedNode node, bool isCut) => new(node.Number.ToString(CultureInfo.InvariantCulture), node.Parent, node.Number, node.Type, node.Role, node.Bounds, "", "", node.Id, IsCut: isCut);

    private RecordedNode Find(string node)
        => NodeRef.TryParse(node, out var parsed) && _nodes.TryGetValue(parsed.Number, out var found) ? found
            : _recording.Nodes.FirstOrDefault(other => other.Id is { } id && node.StartsWith('#') && node.AsSpan(1).SequenceEqual(id))
            ?? throw new JsonRpcException(InspectedAppErrors.NotFound, "The recording has no such node.");
}
