// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp.Agents;

namespace XenoAtom.UI.Mcp.Recordings;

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

    /// <summary>Gets what is canceled when it is closed.</summary>
    public CancellationToken Closed => _closed.Token;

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

        var filter = query.Filter is { IsEmpty: false } ? query.Filter : null;
        var most = query.MaxNodes == 0 ? int.MaxValue : query.MaxNodes;
        var (seen, omitted) = (0, 0);
        var nodes = new List<NodeInfo>();
        if (query.Root is null)
        {
            AddChildren(0);
        }
        else
        {
            Add(Find(query.Root));
        }

        return Task.FromResult(new NodePage(0, GetScene(), nodes, nodes.Count, omitted, _recording.Windows, revealed?.Number.ToString(CultureInfo.InvariantCulture)));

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
            if (seen == most)
            {
                omitted++;
                AddChildren(node.Number);
                return;
            }

            seen++;
            var isOpen = open?.Contains(node.Number) != false;
            var info = Create(node, isCut: !isOpen && _children.Contains(node.Number));
            var index = nodes.Count;
            if (filter?.Matches(info) != false)
            {
                nodes.Add(info);
            }

            var before = omitted;
            if (isOpen)
            {
                AddChildren(node.Number);
            }

            if (omitted > before && filter is null && !nodes.Skip(index + 1).Any(static other => other.IsCut))
            {
                nodes[index] = info with { IsCut = true };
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

    public async Task<Explanation> ExplainAsync(ExplainQuery query, CancellationToken cancellationToken = default)
    {
        const int DefaultLines = 60;
        var maxLines = query.MaxLines == 0 ? DefaultLines : query.MaxLines;
        var window = GetWindow(query.Node);
        if (query.Node is null || FrameCauses.ParseNode(query.Node) == FrameCauses.ParseNode(window))
        {
            var history = new FrameHistory(window);
            history.Add(await GetFramesAsync(history.Next, cancellationToken).ConfigureAwait(false));
            return new Explanation(FrameWriter.WriteOverview(history, _recording.Changes, query.Seconds ?? ExplainQuery.DefaultSeconds, maxLines));
        }

        // It is drawn with the nearest one around it that was drawn.
        var node = Find(query.Node);
        ImmutableArray<ChangeEntry> entries = [.. _recording.Changes.Select(FrameCauses.CreateEntry)];
        var drawn = entries.Where(static entry => entry is { Kind: ChangeKind.Run, Run: RunKind.Record }).Select(static entry => entry.Target.Number).ToHashSet();
        var group = node;
        while (group is not null && !drawn.Contains(group.Number))
        {
            group = _nodes.GetValueOrDefault(group.Parent);
        }

        var lines = new List<string> { Create(node, isCut: false).Line };
        ExplanationWriter.WriteChanges(lines, "Why it was measured or drawn, the newest one last:", ChangeLog.Explain(entries, GetRef(node), group is null ? default : GetRef(group), FrameCauses.ParseNode(window)), maxLines);
        return new Explanation(lines);
    }

    public Task<PickResult> PickAsync(PickRequest request, CancellationToken cancellationToken = default) => Refuse<PickResult>();

    public IAsyncEnumerable<CapturePart> CaptureAsync(CaptureRequest request, CancellationToken cancellationToken = default) => throw CreateRefused();

    /// <summary>Nobody else reads a recording that is open here, and nobody sees a pointer in it.</summary>
    public Task<AgentInfo> IntroduceAsync(AgentRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult(new AgentInfo(0, AgentNames.Clean(request.Name), "", "", request.IsPerson));

    public Task<AgentList> GetAgentsAsync(CancellationToken cancellationToken = default) => Task.FromResult(new AgentList([], 0));

    public Task<CellPage> GetCellsAsync(CellQuery query, CancellationToken cancellationToken = default) => Refuse<CellPage>();

    public Task<ActResult> ActAsync(ActRequest request, CancellationToken cancellationToken = default) => Refuse<ActResult>();

    public Task<ActResult> InputAsync(InputRequest request, CancellationToken cancellationToken = default) => Refuse<ActResult>();

    public Task<ActResult> SetPropertyAsync(PropertyRequest request, CancellationToken cancellationToken = default) => Refuse<ActResult>();

    public Task<WaitResult> WaitAsync(WaitQuery query, CancellationToken cancellationToken = default) => Refuse<WaitResult>();

    public Task<Explanation> LookAsync(LookRequest request, CancellationToken cancellationToken = default) => Refuse<Explanation>();

    /// <summary>Tells only which window is meant. Nobody has recorded the rest.</summary>
    public Task<ProbeResult> ProbeAsync(ProbeRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult(new ProbeResult(request.Node, Window: GetWindow(request.Node), WindowCount: GetWindows().Count));

    // One can have closed before the end. Then only its frames are here.
    private List<string> GetWindows() => [.. _recording.Frames.Select(static frames => frames.Window).Concat(_recording.Windows.Select(static window => window.Window)).Distinct()];

    private string GetWindow(string? node)
    {
        var windows = GetWindows();
        if (node is null)
        {
            return windows switch
            {
                [var only] => only,
                [] => throw new JsonRpcException(InspectedAppErrors.NotFound, "The recording has no window and no frames."),
                _ => throw new JsonRpcException(InspectedAppErrors.Refused, $"The recording has several windows. Say which one: {string.Join(", ", windows.Select(static window => $"[{window}]"))}."),
            };
        }

        if (windows.Find(window => FrameCauses.ParseNode(window) == FrameCauses.ParseNode(node)) is { } same)
        {
            return same;
        }

        var root = Find(node);
        while (_nodes.TryGetValue(root.Parent, out var parent))
        {
            root = parent;
        }

        return windows.Find(window => FrameCauses.ParseNode(window).Number == root.Number) ?? root.Number.ToString(CultureInfo.InvariantCulture);
    }

    private string GetScene() => _recording.Windows is [var only]
        ? only.Scene.ToString(CultureInfo.InvariantCulture)
        : string.Join(", ", _recording.Windows.Select(static window => string.Create(CultureInfo.InvariantCulture, $"{window.Scene} of [{window.Window}]")));

    private static NodeRef GetRef(RecordedNode node) => FrameCauses.ParseNode(node.Number.ToString(CultureInfo.InvariantCulture));

    private static Task<T> Refuse<T>() => Task.FromException<T>(CreateRefused());

    private static JsonRpcException CreateRefused() => new(InspectedAppErrors.Refused, "This is a recording. It has no pictures, no properties and no names of its nodes, and nothing in it can be changed. Look at it with ui_tree, ui_find, ui_get, ui_explain and ui_messages.");

    private static NodeInfo Create(RecordedNode node, bool isCut) => new(node.Number.ToString(CultureInfo.InvariantCulture), node.Parent, node.Number, node.Type, node.Role, node.Bounds,
        new UINode { Type = node.Type, Id = node.Id, Target = GetRef(node) }.ToString(), "", node.Id, IsCut: isCut);

    private RecordedNode Find(string node)
        => NodeRef.TryParse(node, out var parsed) && _nodes.TryGetValue(parsed.Number, out var found) ? found
            : _recording.Nodes.FirstOrDefault(other => other.Id is { } id && node.StartsWith('#') && node.AsSpan(1).SequenceEqual(id))
            ?? throw new JsonRpcException(InspectedAppErrors.NotFound, "The recording has no such node.");
}
