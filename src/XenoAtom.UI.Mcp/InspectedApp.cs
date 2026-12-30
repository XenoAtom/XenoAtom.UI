// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Mcp;

/// <summary>Answers one reader. Only what needs the UI thread runs there: waiting, comparing and making a PNG do not.</summary>
internal sealed partial class InspectedApp(Application application, McpEndpointOptions options, string instance) : IInspectedApp
{
    // A message has at most 64 KiB.
    private const int MaxPageBytes = 52 * 1024;
    private const int MaxNodeBytes = 45 * 1024;
    private const int MaxTextLength = 400;
    private const int MaxLineLength = 1500;
    private const int MaxValueLength = 1500;
    private const int MaxOriginLength = 4000;
    private const int PartLength = 32 * 1024;

    // One goes with its last page. This limit is for a reader that never asks for it, and for many calls at once.
    private const int MaxSnapshots = 16;
    private const int MaxChanges = 40;
    private const int MaxStyles = 20;
    private const int MaxCommands = 100;
    private const int MaxCommandBytes = 16 * 1024;
    private const int DefaultExplainedLines = 60;
    private const int AllNodes = 1_000_000;
    private const int WholeText = 1_000_000;

    private static readonly TimeSpan s_frameTime = TimeSpan.FromMilliseconds(16);
    private static readonly TimeSpan s_quietTime = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan s_timeBetweenSizes = TimeSpan.FromMilliseconds(10);
    private static readonly TimeSpan s_maxTimeToRest = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan s_maxTimeToDraw = TimeSpan.FromSeconds(20);

    private static readonly ConditionalWeakTable<Application, SemaphoreSlim> s_input = [];
    private static readonly ConditionalWeakTable<Application, SemaphoreSlim> s_look = [];

    // Pictures need the most memory. The same reader gets one after the other.
    private readonly SemaphoreSlim _drawing = new(1);
    private readonly Lock _lock = new();
    private readonly List<(long Id, object Content)> _snapshots = [];
    private long _lastSnapshot;

    public Task<AppInfo> GetInfoAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(new AppInfo(instance, McpEndpoint.GetName(application), Environment.ProcessId, options.IsReadOnly, JsonRpcContract<IInspectedApp>.Info.Minor));

    public async Task<NodePage> GetTreeAsync(TreeQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(query.Skip);
        ArgumentOutOfRangeException.ThrowIfNegative(query.MaxNodes);
        var tree = query.Snapshot != 0
            ? Find<Tree>(query.Snapshot)
            : await CallAsync(inspector => ReadTree(inspector, query), cancellationToken).ConfigureAwait(false);
        var nodes = new List<NodeInfo>();
        var size = 0;
        for (var i = query.Skip; i < tree.Nodes.Length; i++)
        {
            var node = query.HasSemantics ? CreateWholeInfo(tree.Nodes[i]) : CreateInfo(tree.Nodes[i]);
            size += GetSize(node);
            if (nodes.Count > 0 && size > MaxPageBytes)
            {
                break;
            }

            nodes.Add(node);
        }

        return new NodePage(Keep(query.Snapshot, tree, isLast: query.Skip + nodes.Count >= tree.Nodes.Length), tree.Scene, nodes, tree.Nodes.Length, tree.Omitted,
            query is { HasSemantics: true, Skip: 0 } ? tree.Windows : null,
            query.Skip == 0 ? GetText(tree.Revealed) : null);
    }

    private static Tree ReadTree(AppInspector inspector, TreeQuery query)
    {
        var filter = query.Filter is { IsEmpty: false } ? query.Filter : null;
        var (open, way) = GetOpen(inspector, query);
        var snapshot = inspector.Capture(new SnapshotOptions
        {
            Tree = query.IsVisual || filter is { NeedsVisualTree: true } ? SnapshotTree.Visual : SnapshotTree.Semantic,
            Target = query.Root is null ? default : Resolve(inspector, query.Root),
            MaxNodes = query.MaxNodes,
            MaxTextLength = filter is null && !query.HasSemantics ? MaxTextLength : WholeText,
            Open = open,
        });
        var nodes = filter is null ? snapshot.Nodes : [.. snapshot.Nodes.Where(node => Matches(filter, node))];
        var revealed = default(NodeRef);
        if (way.Count > 0)
        {
            var targets = nodes.Select(static node => node.Target).ToHashSet();
            revealed = way.Find(targets.Contains);
        }

        return new Tree(nodes, GetScene(snapshot), snapshot.OmittedVisuals, CreateWindows(snapshot), revealed);
    }

    /// <summary>Gets the nodes that are open, and the way from the one to reveal to its window.</summary>
    private static (HashSet<int>? Open, List<NodeRef> Way) GetOpen(AppInspector inspector, TreeQuery query)
    {
        var way = new List<NodeRef>();
        if (query.Open is null)
        {
            return (null, way);
        }

        if (query.Open.Count > TreeQuery.MaxOpen)
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, $"There can be at most {TreeQuery.MaxOpen} open nodes.");
        }

        HashSet<int> open = [.. query.Open];
        for (var visual = query.Reveal is null ? null : inspector.GetVisual(Resolve(inspector, query.Reveal)); visual is not null; visual = visual.Parent)
        {
            var node = inspector.GetNode(visual);
            if (way.Count > 0)
            {
                open.Add(node.Number);
            }

            way.Add(node);
        }

        return (open, way);
    }

    private static WindowInfo[] CreateWindows(UISnapshot snapshot)
        => [.. snapshot.Windows.Select(static window => new WindowInfo(window.Target.ToString(), window.Scene, window.Size.Width, window.Size.Height, window.Scale, window.IsActive, GetText(window.Focus)))];

    public Task<ProbeResult> ProbeAsync(ProbeRequest request, CancellationToken cancellationToken = default) => CallAsync(
        inspector =>
        {
            var window = FindWindow(inspector, request.Node);
            var windowNode = inspector.GetNode(window).ToString();
            var visual = request.Place is { } place ? SnapshotBuilder.FindVisual(window, new PointF64(place.X, place.Y))
                : request is { Node: { } node, IsFocused: false } ? inspector.GetVisual(Resolve(inspector, node))
                : window.FocusedVisual;
            if (visual is null)
            {
                return new ProbeResult(Window: windowNode, WindowState: window.State.ToString(), WindowCount: application.Windows.Count);
            }

            // The visuals under the pointer are around each other, and the inner one comes later in the tree.
            var over = default(NodeRef);
            foreach (var other in inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual, Target = inspector.GetNode(window), MaxNodes = AllNodes, MaxTextLength = 1 }).Nodes)
            {
                if (inspector.GetVisual(other.Target) is { IsHovered: true })
                {
                    over = other.Target;
                }
            }

            return new ProbeResult(
                inspector.GetNode(visual).ToString(),
                visual.IsEffectivelyVisible,
                visual.IsEffectivelyEnabled,
                visual.IsHovered,
                GetText(over),
                windowNode,
                window.State.ToString(),
                request.HasLocator ? CreateLocator(inspector, visual, isAround: request.Place is not null) : null,
                application.Windows.Count);
        },
        cancellationToken);

    /// <summary>Finds out how a test finds a visual. What is at a place can be a part of a control, such as the label of a button, and then the control counts.</summary>
    private static NodeLocator CreateLocator(AppInspector inspector, Visual visual, bool isAround)
    {
        var isSecret = SnapshotBuilder.IsSecret(visual);
        var snapshot = inspector.Capture(new SnapshotOptions { MaxNodes = AllNodes, MaxTextLength = WholeText });
        UINode? found = null;
        for (var current = visual; current is not null && found is null; current = isAround ? current.Parent : null)
        {
            var target = inspector.GetNode(current);
            found = snapshot.Nodes.Where(node => node.Target == target).Select(static node => (UINode?)node).FirstOrDefault();
        }

        var id = found is { } semantic ? semantic.Id : visual.Id;

        // A test looks in all windows.
        id = id is null || id.Length > MaxTextLength || inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual, MaxNodes = AllNodes, MaxTextLength = 1 }).Nodes.Count(node => node.Id == id) > 1 ? null : id;
        if (found is not { } known)
        {
            return new NodeLocator(nameof(Role.None), Name: null, id, Index: 0, Count: 0, isSecret);
        }

        var name = known.Name is { Length: <= MaxTextLength } ? known.Name : null;
        var same = snapshot.Nodes.Where(node => node.Role == known.Role && (name is null || node.Name == name)).Select(static node => node.Target).ToList();
        return new NodeLocator(known.Role.ToString(), name, id, same.IndexOf(known.Target), same.Count, isSecret);
    }

    public Task<PickResult> PickAsync(PickRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Places is not { Count: <= PickRequest.MaxPlaces })
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, $"There can be at most {PickRequest.MaxPlaces} places.");
        }

        return CallAsync(
            inspector =>
            {
                var window = FindWindow(inspector, request.Window);
                var found = Find(inspector, window, MaxTextLength);

                // Long texts at each place are too much for one answer, and their start says which node it is.
                return new PickResult(found.Sum(static node => node is null ? 0 : GetSize(node)) <= MaxPageBytes ? found : Find(inspector, window, MaxTextLength / 10));
            },
            cancellationToken);

        NodeInfo?[] Find(AppInspector inspector, Window window, int maxTextLength)
        {
            var snapshot = inspector.Capture(new SnapshotOptions
            {
                Tree = request.IsVisual ? SnapshotTree.Visual : SnapshotTree.Semantic,
                Target = inspector.GetNode(window),
                MaxNodes = AllNodes,
                MaxTextLength = maxTextLength,
            });
            var nodes = snapshot.Nodes.ToDictionary(static node => node.Target);
            return [.. request.Places.Select(place =>
            {
                // A panel and the label of a button are not in the semantic tree, but what is around them is.
                for (var visual = SnapshotBuilder.FindVisual(window, new PointF64(place.X, place.Y)); visual is not null; visual = visual.Parent)
                {
                    if (nodes.TryGetValue(inspector.GetNode(visual), out var node))
                    {
                        return CreateInfo(node);
                    }
                }

                return null;
            })];
        }
    }

    public async Task<DetailPage> GetDetailsAsync(DetailQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(query.Skip);
        var content = query.Snapshot != 0
            ? Find<Details>(query.Snapshot)
            : await CallAsync(inspector => ReadDetails(inspector, query.Node), cancellationToken).ConfigureAwait(false);

        var details = content.Visual;
        var node = CreateInfo(content.Node);
        var isFirst = query.Snapshot == 0;
        string[] styles = isFirst ? [.. details.Styles.Take(MaxStyles).Select(static style => $"{Cut(style.Name, 100)} from {(style.SetBy.IsNone ? "the app" : $"[{style.SetBy}]")}")] : [];
        var commands = isFirst ? WriteCommands(content.Commands) : null;
        List<string>? reads = null;
        if (isFirst)
        {
            // What its group reads while it is drawn is an answer of its own, because it belongs to all visuals of the group.
            ExplanationWriter.WriteReads(reads = [], details.Reads.Where(static run => run.Run != RunKind.Record).SelectMany(static run => run.Reads), indentation: "");
        }

        var size = GetSize(node) + styles.Sum(GetSize) + (commands?.Sum(GetSize) ?? 0) + (reads?.Sum(GetSize) ?? 0);
        var properties = new List<PropertyInfo>();
        for (var i = query.Skip; i < details.Properties.Length; i++)
        {
            var property = details.Properties[i];
            var info = new PropertyInfo(
                Cut(property.Name, MaxTextLength)!,
                Cut(property.Type, MaxTextLength)!,
                property.CanSet,
                property.CanOverride,
                property.IsBound,
                property.IsOverridden,
                property.IsSecret,
                Cut(property.Value, MaxValueLength),
                Cut(property.Error, MaxTextLength),
                WriteOrigin(property.Origin) ?? (content.HasTextSource ? DescribeText(property.Name) : null),
                property is { IsDefault: false, IsBound: false, CanSet: true } ? Cut(property.Default ?? "null", MaxTextLength) : null,
                property.Choices is { Count: <= PropertyInfo.MaxChoices } choices ? choices : null);
            size += 150 + (info.Choices?.Sum(GetSize) ?? 0) + GetSize(info.Name) + GetSize(info.Type) + GetSize(info.Value) + GetSize(info.Error) + GetSize(info.Origin) + GetSize(info.Default);

            // The first page can be full before the first property. Each other one has at least one.
            if (size > MaxPageBytes && (isFirst || properties.Count > 0))
            {
                break;
            }

            properties.Add(info);
        }

        return new DetailPage(
            Keep(query.Snapshot, content, isLast: query.Skip + properties.Count >= details.Properties.Length),
            node,
            details.FullType,
            GetNumber(details.Hints.Natural.Width),
            GetNumber(details.Hints.Natural.Height),
            CreateBox(details.VisibleBounds),
            details.Theme,
            styles,
            properties,
            details.Properties.Length,
            GetText(details.DisabledBy),
            details.Renderer,
            GetText(details.CoveredBy),
            reads,
            commands,
            content.IsCutOff);
    }

    /// <summary>Tells how the two properties for the text of a label belong together. The function has no origin of its own, because the layout runs it.</summary>
    private static string? DescribeText(string property) => property switch
    {
        nameof(TextBlock.Source) => "this function, which the layout runs, so what the layout reads counts",
        nameof(TextBlock.Text) => "nothing, because the Source counts",
        _ => null,
    };

    /// <summary>The first line of a source is the property itself, which the reader knows already.</summary>
    private static string? WriteOrigin(ValueSource? origin)
    {
        if (origin?.ToString() is not { } text || text.IndexOf('\n') is var end && end < 0)
        {
            return null;
        }

        return Cut(string.Join('\n', text[(end + 1)..].Split('\n').Select(static line => line.StartsWith("  ", StringComparison.Ordinal) ? line[2..] : line)), MaxOriginLength);
    }

    private static List<string>? WriteCommands(IReadOnlyList<CommandInfo>? commands)
    {
        if (commands is null)
        {
            return null;
        }

        var lines = new List<string>();
        var size = 0;
        foreach (var command in commands)
        {
            var line = $"\"{Cut(command.Text, 200)}\"{(command.Gesture is null ? "" : $" {command.Gesture}")}"
                + $"{(command.IsRunning ? " (Running)" : command.IsEnabled ? "" : " (Disabled)")}{command.IsChecked switch { true => " = on", false => " = off", null => "" }}"
                + $"{(command.Owner.IsNone ? ", of the app" : $", of [{command.Owner}]")}{(command.Description is null ? "" : $": {Cut(command.Description, 200)}")}";
            size += GetSize(line);
            if (lines.Count == MaxCommands || size > MaxCommandBytes)
            {
                lines.Add(string.Create(CultureInfo.InvariantCulture, $"… {commands.Count - lines.Count} more"));
                break;
            }

            lines.Add(line);
        }

        return lines;
    }

    public async IAsyncEnumerable<CapturePart> CaptureAsync(CaptureRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        PictureResult picture;
        byte[] data;
        string window;
        await _drawing.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            (picture, data, window) = await DrawAsync(request, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _drawing.Release();
        }

        var bitmap = picture.Bitmap!;
        yield return new CapturePart(default, new CaptureInfo(picture.Scene, bitmap.Width, bitmap.Height, picture.Origin.X, picture.Origin.Y, picture.Scale, picture.IsCut, data.Length, window, GetText(picture.CoveredBy)));
        for (var start = 0; start < data.Length; start += PartLength)
        {
            yield return new CapturePart(data.AsMemory(start, Math.Min(PartLength, data.Length - start)));
        }
    }

    public Task<ActResult> ActAsync(ActRequest request, CancellationToken cancellationToken = default)
    {
        if (!EnumNames.TryParse<SemanticActions>(request.Action, out var action))
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, $"There is no action \"{request.Action}\". The actions are {string.Join(", ", Enum.GetNames<SemanticActions>().Skip(1))}.");
        }

        return ChangeAsync(
            inspector =>
            {
                var target = Resolve(inspector, request.Node);
                var isSecret = SnapshotBuilder.IsSecret(inspector.GetVisual(target)!);
                return (Perform(inspector, target, action, request.Value), isSecret);
            },
            afterChange: null,
            cancellationToken);
    }

    public async Task<ActResult> InputAsync(InputRequest request, CancellationToken cancellationToken = default)
    {
        // An application has one pointer and one keyboard, so the input of two calls never mixes, also when they come from two readers.
        var turn = s_input.GetValue(application, static _ => new SemaphoreSlim(1));
        await turn.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<ProgramInput> events = [];
            Window? window = null;
            return await ChangeAsync(
                inspector =>
                {
                    (window, events) = CreateInput(inspector, request);
                    return (true, window.FocusedVisual is { } focused && SnapshotBuilder.IsSecret(focused));
                },
                () => SendAsync(window!, events, cancellationToken),
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            turn.Release();
        }
    }

    /// <summary>Sends events, and lets a button or a key go when the reader has gone or the window thread does not answer in between.</summary>
    /// <returns>Whether the window was there.</returns>
    private async Task<bool> SendAsync(Window window, List<ProgramInput> events, CancellationToken cancellationToken)
    {
        ProgramInput? release = null;
        try
        {
            for (var i = 0; i < events.Count; i++)
            {
                // What moves goes at the rate of a display, as with a person. The clock of the application says when it was.
                var kind = events[i].Input?.Kind;
                if (i > 0 && kind is InputEventKind.PointerMoved or InputEventKind.PointerScrolled)
                {
                    await Task.Delay(s_frameTime, cancellationToken).ConfigureAwait(false);
                }
                else if (i > 0 && kind == InputEventKind.PointerPressed && events[i - 1].Input?.Kind == InputEventKind.PointerReleased)
                {
                    // A person is slower than the app, so the second click goes to what the first one has opened.
                    await FinishTurnAsync(window, cancellationToken).ConfigureAwait(false);
                }

                release = kind switch
                {
                    InputEventKind.PointerPressed => new InputEvent { Kind = InputEventKind.PointerCanceled },
                    InputEventKind.KeyDown => events[i].Input!.Value with { Kind = InputEventKind.KeyUp },
                    _ => release,
                };
                var sending = SendAsync(events[i]);
                if (kind is InputEventKind.PointerReleased or InputEventKind.KeyUp)
                {
                    // It is on its way, also when nobody waits for it any more.
                    release = null;
                }

                if (!await sending.WaitAsync(options.Patience, cancellationToken).ConfigureAwait(false))
                {
                    // The first event has found no window, or one of them has closed it, which is fine.
                    release = null;
                    return i > 0;
                }
            }
        }
        finally
        {
            if (release is { } last)
            {
                try
                {
                    _ = SendAsync(last);
                }
                catch (Exception exception) when (exception is InvalidOperationException)
                {
                    // The application has ended. What went wrong before counts.
                }
            }
        }

        // The turn of this call also handles the input.
        return await CallAsync(static _ => true, cancellationToken).ConfigureAwait(false);

        Task<bool> SendAsync(in ProgramInput input)
        {
            var time = ApplicationInfo.GetTime(application.TimeProvider);
            return input.Input is { } device ? application.SendInput(window, device with { Time = time }) : application.SendText(window, input.Text with { Time = time });
        }
    }

    public async Task<WaitResult> WaitAsync(WaitQuery query, CancellationToken cancellationToken = default)
    {
        if (query.Seconds is not (> 0 and <= WaitQuery.MaxSeconds))
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, $"The time to wait is more than 0 and at most {WaitQuery.MaxSeconds} seconds.");
        }

        var time = TimeSpan.FromSeconds(query.Seconds);
        if (query.Filter is not { IsEmpty: false } filter)
        {
            var turns = new TurnCounter();
            try
            {
                await CallAsync(
                    inspector =>
                    {
                        inspector.TurnEnded += turns.OnTurnEnded;
                        return true;
                    },
                    cancellationToken).ConfigureAwait(false);
                var isQuiet = await WaitForRestAsync(turns, time, cancellationToken).ConfigureAwait(false);
                return new WaitResult(isQuiet, await CallAsync(static inspector => GetScene(CaptureAll(inspector)), cancellationToken).ConfigureAwait(false));
            }
            finally
            {
                StopListening(turns.OnTurnEnded);
            }
        }

        // It looks when something has changed, and not from time to time. Only a panel is not in the updates, so for one it looks after each turn.
        var found = new TaskCompletionSource<WaitResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        IDisposable? listening = null;
        void Look()
        {
            try
            {
                if (!found.Task.IsCompleted && Check(AppInspector.Get(application)) is { IsMet: true } result)
                {
                    found.TrySetResult(result with { HasWaited = true });
                }
            }
            catch (Exception exception)
            {
                found.TrySetException(CreateFailed(AppInspector.Get(application), exception));
            }
        }

        void Hear(SemanticUpdate update)
        {
            // The first update is the tree in which it was not found.
            if (listening is not null && (query.IsGone || update.Nodes.Any(node => Matches(filter, node))))
            {
                Look();
            }
        }

        void End() => found.TrySetException(CreateEnded());

        try
        {
            var first = await CallAsync(
                inspector =>
                {
                    var first = Check(inspector);
                    if (!first.IsMet)
                    {
                        if (filter.NeedsVisualTree)
                        {
                            inspector.TurnEnded += Look;
                        }
                        else
                        {
                            listening = inspector.Semantics.Listen(Hear);
                        }

                        application.Ended += End;
                    }

                    return first;
                },
                cancellationToken).ConfigureAwait(false);
            return first.IsMet ? first : await found.Task.WaitAsync(time, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // It can have come true since the last look.
            return await CallAsync(inspector => Check(inspector) with { HasWaited = true }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ = McpEndpoint.RunLastAsync(
                application,
                () =>
                {
                    listening?.Dispose();
                    application.TurnEnded -= Look;
                    application.Ended -= End;
                });
        }

        WaitResult Check(AppInspector inspector)
        {
            var snapshot = inspector.Capture(new SnapshotOptions { Tree = filter.NeedsVisualTree ? SnapshotTree.Visual : SnapshotTree.Semantic, MaxNodes = AllNodes, MaxTextLength = WholeText });
            foreach (var node in snapshot.Nodes)
            {
                if (Matches(filter, node))
                {
                    return new WaitResult(!query.IsGone, GetScene(snapshot), CreateInfo(node));
                }
            }

            return new WaitResult(query.IsGone, GetScene(snapshot));
        }
    }

    public Task<Explanation> ExplainAsync(ExplainQuery query, CancellationToken cancellationToken = default)
    {
        if (query.Seconds is not (null or (> 0 and <= 3600)))
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, "The time to look back is more than 0 and at most 3600 seconds.");
        }

        if (query.MaxLines is < 0 or > ExplainQuery.LargestMaxLines)
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, $"There can be at most {ExplainQuery.LargestMaxLines} lines.");
        }

        return CallAsync(
            inspector =>
            {
                var window = FindWindow(inspector, query.Node);
                var visual = query.Node is null ? window : inspector.GetVisual(Resolve(inspector, query.Node))!;
                var maxLines = query.MaxLines == 0 ? DefaultExplainedLines : query.MaxLines;
                return Limit(inspector.Read(_ => ReferenceEquals(visual, window)
                    ? ExplanationWriter.WriteWindow(inspector, window, GetSpan(window), maxLines)
                    : ExplanationWriter.WriteNode(inspector, visual, inspector.GetDetails(inspector.GetNode(visual))!, maxLines)));
            },
            cancellationToken);

        TimeSpan GetSpan(Window window)
        {
            var span = TimeSpan.FromSeconds(query.Seconds ?? ExplainQuery.DefaultSeconds);
            return query.Seconds is null && application.Changes?.GetTimeSinceCause(window) is { } time && time > span ? time + span : span;
        }

        static Explanation Limit(List<string> lines)
        {
            var size = 0;
            for (var i = 0; i < lines.Count; i++)
            {
                lines[i] = Cut(lines[i], MaxLineLength)!;
                size += GetSize(lines[i]);
                if (size > MaxPageBytes)
                {
                    var left = lines.Count - i;
                    lines.RemoveRange(i, left);
                    lines.Add(string.Create(CultureInfo.InvariantCulture, $"… {left} more lines. Ask for fewer lines, or for one node."));
                    break;
                }
            }

            return new Explanation(lines);
        }
    }

    public async Task<Explanation> LookAsync(LookRequest request, CancellationToken cancellationToken = default)
    {
        // The next request needs the size that this one has got, also when it only gives the other length.
        var turn = s_look.GetValue(application, static _ => new SemaphoreSlim(1));
        await turn.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await ChangeLookAsync(request, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            turn.Release();
        }
    }

    private async Task<Explanation> ChangeLookAsync(LookRequest request, CancellationToken cancellationToken)
    {
        var isQuiet = true;
        var hasChanged = request with { Node = null } != new LookRequest();
        if (hasChanged)
        {
            var result = await ChangeAsync(
                inspector =>
                {
                    var target = request.Node is null ? default : Resolve(inspector, request.Node);
                    if ((inspector.GetVisual(target) ?? application.Windows.FirstOrDefault()) is { } visual)
                    {
                        application.Changes?.BeginTool("Look", visual);
                    }

                    try
                    {
                        LookEditor.Get(application).Change(inspector, target, request);
                    }
                    finally
                    {
                        application.Changes?.EndInput();
                    }

                    return (true, false);
                },
                WaitForSizesAsync,
                cancellationToken).ConfigureAwait(false);
            isQuiet = result.IsQuiet;
        }

        var lines = await CallAsync(inspector => LookEditor.Get(application).Write(inspector, hasChanged), cancellationToken).ConfigureAwait(false);
        if (!isQuiet)
        {
            lines.Add("The app still changes or moves something. Wait with ui_wait before a picture.");
        }

        return new Explanation(lines);

        // The system tells a new size when it likes, and until then the app is at rest with the old one.
        async Task<bool> WaitForSizesAsync()
        {
            var end = Environment.TickCount64 + (long)s_maxTimeToRest.TotalMilliseconds;
            while (!await CallAsync(_ => LookEditor.Get(application).HasSizes(), cancellationToken).ConfigureAwait(false) && Environment.TickCount64 < end)
            {
                await Task.Delay(s_timeBetweenSizes, cancellationToken).ConfigureAwait(false);
            }

            return true;
        }
    }

    public Task<Explanation> GetMessagesAsync(CancellationToken cancellationToken = default) => CallAsync(
        inspector =>
        {
            var (lines, omitted) = MessageLog.Get(application).Write(inspector);

            // The newest ones say what is wrong now.
            var first = lines.Count;
            for (var size = 0; first > 0 && (size += GetSize(lines[first - 1])) <= MaxPageBytes; first--)
            {
            }

            omitted += first;
            return new Explanation(omitted == 0 ? lines : [string.Create(CultureInfo.InvariantCulture, $"… {omitted} older ones"), .. lines.Skip(first)]);
        },
        cancellationToken);

    public Task<ActResult> SetPropertyAsync(PropertyRequest request, CancellationToken cancellationToken = default)
    {
        return ChangeAsync(Change, afterChange: null, cancellationToken);

        (bool IsDone, bool IsSecret) Change(AppInspector inspector)
        {
            var target = Resolve(inspector, request.Node);

            // A label can follow the same state as a field for a password.
            var isSecret = request.Value is not null && inspector.GetDetails(target)?.Properties.Any(property => property.Name == request.Property && property.IsSecret) == true;
            var isDone = request.Change switch
            {
                PropertyChange.Set => inspector.SetProperty(target, request.Property, request.Value),
                PropertyChange.Override => inspector.OverrideProperty(target, request.Property, request.Value),
                PropertyChange.Reset => inspector.ResetProperty(target, request.Property),
                _ => throw new JsonRpcException(InspectedAppErrors.Refused, $"There is no change {request.Change}."),
            };
            return (isDone, isSecret);
        }
    }

    /// <summary>Does an action. What is wrong with the request is said before, so an exception after that comes from the code of the application.</summary>
    private static bool Perform(AppInspector inspector, NodeRef target, SemanticActions action, string? value)
    {
        var visual = inspector.GetVisual(target)!;
        var actions = SnapshotBuilder.Describe(visual).Actions;
        if (!Enum.IsDefined(action) || action == SemanticActions.None || (actions & action) == 0)
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, $"[{target}] does not have the action {action}. It has {(actions == SemanticActions.None ? "none" : actions)}.");
        }

        if ((action is SemanticActions.SetValue or SemanticActions.GoToItem) != (value is not null))
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, "A value belongs to fill, and to no other action.");
        }

        try
        {
            return inspector.Perform(target, action, value, ActionOrigin.Agent);
        }
        catch (Exception exception)
        {
            throw SnapshotBuilder.IsSecret(visual) ? CreateFailed(exception, message: null) : CreateFailed(inspector, exception);
        }
    }

    private static Window FindWindow(AppInspector inspector, string? node)
    {
        if (node is not null)
        {
            return inspector.GetVisual(Resolve(inspector, node))!.Window!;
        }

        var windows = inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual }).Windows;
        return windows.Length == 1 ? (Window)inspector.GetVisual(windows[0].Target)! : throw CreateNoWindow(windows);
    }

    private static (Window Window, List<ProgramInput> Events) CreateInput(AppInspector inspector, InputRequest request)
    {
        if (request.Count is < 1 or > InputRequest.MaxCount)
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, $"The count is from 1 to {InputRequest.MaxCount}.");
        }

        var window = FindWindow(inspector, request.Node);
        var modifiers = Parse(request.Modifiers, KeyModifiers.None);
        var events = new List<ProgramInput>();
        if (request.Kind == InputKind.Text)
        {
            var text = VerifyText(request.Text);
            FocusFirst(inspector, window, request.Node);
            if (window.IsBlocked || window.FocusedVisual is not { IsEffectivelyEnabled: true } focused || focused.GetTextInput() is null)
            {
                throw new JsonRpcException(InspectedAppErrors.Refused, "No node that takes text has the keyboard. Give the node of a field.");
            }

            var characters = StringInfo.GetTextElementEnumerator(text);
            while (characters.MoveNext())
            {
                var character = characters.GetTextElement();
                var commit = new TextInputEvent { Kind = TextInputEventKind.Commit, Text = character, Caret = character.Length };
                var (letter, shift) = TypedKey.Find(character);
                if (letter == Key.None)
                {
                    events.Add(commit);
                    continue;
                }

                events.Add(new InputEvent { Kind = InputEventKind.KeyDown, Key = letter, Modifiers = shift });
                events.Add(commit);
                events.Add(new InputEvent { Kind = InputEventKind.KeyUp, Key = letter, Modifiers = shift });
            }

            return (window, events);
        }

        if (request.Kind == InputKind.Key)
        {
            var key = Parse<Key>(request.Key ?? throw new JsonRpcException(InspectedAppErrors.Refused, "The key is missing."), default);
            FocusFirst(inspector, window, request.Node);
            for (var i = 0; i < request.Count; i++)
            {
                events.Add(new InputEvent { Kind = InputEventKind.KeyDown, Key = key, Modifiers = modifiers });
                events.Add(new InputEvent { Kind = InputEventKind.KeyUp, Key = key, Modifiers = modifiers });
            }

            return (window, events);
        }

        if (request.Kind is not (InputKind.Hover or InputKind.Click or InputKind.Wheel or InputKind.Drag))
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, $"There is no kind {request.Kind} of input.");
        }

        var start = GetPlace(inspector, window, request);
        var move = new InputEvent { Kind = InputEventKind.PointerMoved, Position = start, Modifiers = modifiers };

        // A pointer that is there already does not move before a click.
        if (request.Kind == InputKind.Hover || window.PointerPosition != start)
        {
            events.Add(move);
        }

        switch (request.Kind)
        {
            case InputKind.Click:
                var button = Parse(request.Button, PointerButton.Left);
                var held = button switch
                {
                    PointerButton.Left => PointerButtons.Left,
                    PointerButton.Middle => PointerButtons.Middle,
                    PointerButton.Right => PointerButtons.Right,
                    PointerButton.Back => PointerButtons.Back,
                    PointerButton.Forward => PointerButtons.Forward,
                    _ => throw new JsonRpcException(InspectedAppErrors.Refused, "A click needs a button."),
                };
                for (var i = 0; i < request.Count; i++)
                {
                    events.Add(move with { Kind = InputEventKind.PointerPressed, Button = button, HeldButtons = held });
                    events.Add(move with { Kind = InputEventKind.PointerReleased, Button = button });
                }

                break;
            case InputKind.Wheel:
                VerifyNumber(request.DeltaX);
                VerifyNumber(request.DeltaY);
                for (var i = 0; i < request.Count; i++)
                {
                    events.Add(move with { Kind = InputEventKind.PointerScrolled, Scroll = new ScrollDelta(request.DeltaX, request.DeltaY) { Source = ScrollSource.Wheel } });
                }

                break;
            case InputKind.Drag:
                if (request is not { ToX: { } toX, ToY: { } toY })
                {
                    throw new JsonRpcException(InspectedAppErrors.Refused, "A drag needs the place where it ends.");
                }

                VerifyNumber(toX);
                VerifyNumber(toY);
                events.Add(move with { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });

                // A person does not jump, and what starts a drag waits for a small way.
                for (var i = 1; i <= InputRequest.DragSteps; i++)
                {
                    var place = new PointF64(start.X + ((toX - start.X) * i / InputRequest.DragSteps), start.Y + ((toY - start.Y) * i / InputRequest.DragSteps));
                    events.Add(move with { Position = place, HeldButtons = PointerButtons.Left });
                }

                events.Add(move with { Kind = InputEventKind.PointerReleased, Position = new PointF64(toX, toY), Button = PointerButton.Left });
                break;
        }

        return (window, events);
    }

    /// <summary>Gives the keyboard to the node of a key or a text. A window keeps it where it is.</summary>
    private static void FocusFirst(AppInspector inspector, Window window, string? node)
    {
        if (node is null || inspector.GetVisual(Resolve(inspector, node)) is not { } visual || ReferenceEquals(visual, window) || visual.IsFocused)
        {
            return;
        }

        var target = inspector.GetNode(visual);
        if (!Perform(inspector, target, SemanticActions.Focus, value: null))
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, $"[{target}] does not take the keyboard: it is disabled or hidden, or behind a dialog.");
        }
    }

    /// <summary>What is wrong with a text is said without the text: it can be for a secret.</summary>
    private static string VerifyText(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, "The text is missing.");
        }

        if (text.Length > InputRequest.MaxTextLength)
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, $"The text has {text.Length} characters, and at most {InputRequest.MaxTextLength} can be written with keys. The action SetValue (fill) takes a longer one.");
        }

        return text.Any(char.IsControl)
            ? throw new JsonRpcException(InspectedAppErrors.Refused, "The text has a character such as a new line or a tab. Press Enter or Tab as a key, or use the action SetValue (fill).")
            : text;
    }

    private static PointF64 GetPlace(AppInspector inspector, Window window, InputRequest request)
    {
        var size = inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual, Target = inspector.GetNode(window), MaxNodes = 1 }).Windows[0].Size;
        PointF64 place;
        if (request is { X: { } x, Y: { } y })
        {
            place = new PointF64(x, y);
        }
        else if (request is { X: null, Y: null, Node: { } node })
        {
            place = inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual, Target = Resolve(inspector, node), MaxNodes = 1 }).Nodes[0].Bounds.Center;
        }
        else
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, "Give a node, or both x and y.");
        }

        return place.X >= 0 && place.Y >= 0 && place.X < size.Width && place.Y < size.Height
            ? place
            : throw new JsonRpcException(InspectedAppErrors.Refused, string.Create(CultureInfo.InvariantCulture, $"The place ({place.X:0.##}, {place.Y:0.##}) is outside of the window, which has {size.Width:0.##} × {size.Height:0.##}. Scroll the node into view first."));
    }

    private static T Parse<T>(string? text, T missing) where T : struct, Enum
    {
        if (string.IsNullOrEmpty(text))
        {
            return missing;
        }

        return EnumNames.TryParse<T>(text, out var value) || (typeof(T) == typeof(KeyModifiers) && EnumNames.TryParseFlags(text, out value))
            ? value
            : throw new JsonRpcException(InspectedAppErrors.Refused, $"There is no {typeof(T).Name} \"{Cut(text, 100)}\". There are {string.Join(", ", Enum.GetNames<T>())}.");
    }

    private static void VerifyNumber(double number)
    {
        if (!double.IsFinite(number))
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, "A place and a step of the wheel must be finite numbers.");
        }
    }

    private async Task<(PictureResult Picture, byte[] Data, string Window)> DrawAsync(CaptureRequest request, CancellationToken cancellationToken)
    {
        var (inspector, picture, window) = await CallAsync(
            inspector =>
            {
                var picture = CreatePictureRequest(inspector, request);
                return (inspector, picture, inspector.GetNode(inspector.GetVisual(picture.Target)!.Window!).ToString());
            },
            cancellationToken).ConfigureAwait(false);
        PictureResult result;
        try
        {
            result = await inspector.RenderAsync(picture, cancellationToken).WaitAsync(s_maxTimeToDraw, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            throw new JsonRpcException(InspectedAppErrors.NotAnswering, $"There was no picture after {GetSeconds(s_maxTimeToDraw)} seconds. The app always changes something, or its UI thread hangs.{WriteActivity()}");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw CreateEnded();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The picture is too large, or the code of the application that draws has failed. When the application has ended, this call says so.
            throw await CallAsync(
                inspector => exception is ArgumentException && !inspector.QuotesSecret(exception.Message)
                    ? new JsonRpcException(InspectedAppErrors.Refused, exception.Message)
                    : CreateFailed(inspector, exception),
                cancellationToken).ConfigureAwait(false);
        }

        return result.Status switch
        {
            PictureStatus.Ready => (result, result.Bitmap!.Encode(new PngEncodeOptions()), window),
            PictureStatus.NotVisible => throw new JsonRpcException(InspectedAppErrors.NotVisible, "Nothing of it can be seen: it is hidden, outside of the window, or cut off by something around it. Take a picture of the window, or look at its bounds."),
            PictureStatus.Gone => throw CreateGone(request.Node ?? "the window"),
            _ => throw new JsonRpcException(InspectedAppErrors.NotReady, "The window has not drawn anything yet. Ask again."),
        };
    }

    /// <summary>A picture that would have too many pixels gets a smaller scale.</summary>
    private static PictureRequest CreatePictureRequest(AppInspector inspector, CaptureRequest request)
    {
        if (!double.IsFinite(request.Scale) || request.Padding is not (null or >= 0 and <= 10_000))
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, "The scale must be a finite number, and the padding one from 0 to 10000.");
        }

        var target = request.Node is null ? default : Resolve(inspector, request.Node);
        var snapshot = inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual, Target = target, MaxNodes = 1 });
        if (snapshot.Windows.Length != 1)
        {
            throw CreateNoWindow(snapshot.Windows);
        }

        var window = snapshot.Windows[0];
        var size = window.Size;
        if (request.Region is { } region)
        {
            size = new SizeF64(Math.Min(size.Width, region.Width), Math.Min(size.Height, region.Height));
        }
        else if (!target.IsNone && snapshot.Nodes.Length > 0)
        {
            var (bounds, padding) = (snapshot.Nodes[0].Bounds, request.Padding ?? PictureRequest.DefaultPadding);
            size = new SizeF64(Math.Min(size.Width, bounds.Width + (2 * padding)), Math.Min(size.Height, bounds.Height + (2 * padding)));
        }

        var scale = request.Scale == 0 ? window.Scale : request.Scale;
        var maxPixels = Math.Min(request.MaxPixels <= 0 ? CaptureRequest.DefaultMaxPixels : request.MaxPixels, PictureRequest.MaxPixels);

        // The edges are rounded to whole pixels, so a thin part has more than its size says.
        while (scale > 0.001 && (Math.Ceiling(size.Width * scale) + 1) * (Math.Ceiling(size.Height * scale) + 1) > maxPixels)
        {
            scale *= 0.95;
        }

        return new PictureRequest
        {
            Target = target.IsNone ? window.Target : target,
            Region = request.Region is { } part ? RectF64.FromSize(part.X, part.Y, part.Width, part.Height) : null,
            Padding = request.Padding,
            Scale = scale,
            ShowNumbers = request.ShowNumbers,
        };
    }

    /// <summary>Changes something, waits until the application is at rest, and compares the trees.</summary>
    /// <param name="change">Runs on the UI thread, and returns whether it was done, and whether it was about a secret.</param>
    /// <param name="afterChange">What follows outside of the UI thread and returns whether it was done, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    private async Task<ActResult> ChangeAsync(Func<AppInspector, (bool IsDone, bool IsSecret)> change, Func<Task<bool>>? afterChange, CancellationToken cancellationToken)
    {
        if (options.IsReadOnly)
        {
            throw new JsonRpcException(InspectedAppErrors.ReadOnly, "This app only lets you look. It has started its endpoint with IsReadOnly.");
        }

        var turns = new TurnCounter();
        var isDone = false;
        var scene = "";
        var isSecret = false;
        var messages = 0L;

        // The focus can go on to a secret while keys are on their way.
        ChangeRecorder? recorder = null;
        var secretInputs = 0L;
        try
        {
            ((isDone, isSecret), var before) = await CallAsync(
                inspector =>
                {
                    var before = CaptureAll(inspector);
                    inspector.TurnEnded += turns.OnTurnEnded;
                    messages = MessageLog.Get(application).Total;
                    recorder = application.Changes;
                    secretInputs = recorder?.SecretInputs ?? 0;
                    return (change(inspector), before);
                },
                cancellationToken).ConfigureAwait(false);
            scene = GetScene(before);
            if (afterChange is not null)
            {
                isDone = await afterChange().ConfigureAwait(false);
            }

            var isQuiet = await WaitForRestAsync(turns, s_maxTimeToRest, cancellationToken).ConfigureAwait(false);
            var (after, hasMessages) = await CallAsync(inspector => (CaptureAll(inspector), MessageLog.Get(application).Total > messages), cancellationToken).ConfigureAwait(false);
            var changes = Compare(before, after);
            var count = 0;
            for (var size = 0; count < Math.Min(changes.Count, MaxChanges); count++)
            {
                size += GetSize(changes[count]);
                if (size > MaxPageBytes)
                {
                    break;
                }
            }

            return new ActResult(isDone, isQuiet, GetScene(after), scene, changes.Take(count).ToArray(), changes.Count - count, IsAboutSecret(), HasMessages: hasMessages);
        }
        catch (JsonRpcException exception) when (isDone)
        {
            // Nothing may say now that it was not done.
            return exception.Code switch
            {
                JsonRpcErrorCodes.Unavailable => new ActResult(isDone, IsQuiet: true, scene, scene, ["The app has ended."], 0, IsAboutSecret(), HasEnded: true),
                InspectedAppErrors.NotAnswering or InspectedAppErrors.Unknown
                    => throw new JsonRpcException(InspectedAppErrors.Unknown, $"It was done, but then the UI thread of the app did not answer any more: a handler works or hangs.{WriteActivity()}"),
                _ => new ActResult(isDone, IsQuiet: true, scene, scene, [$"What has changed cannot be told. {exception.Message}"], 0, IsAboutSecret()),
            };
        }
        catch (TimeoutException)
        {
            throw new JsonRpcException(InspectedAppErrors.Unknown, "The window thread of the app does not answer. A part of the input can have arrived.");
        }
        finally
        {
            StopListening(turns.OnTurnEnded);
        }

        bool IsAboutSecret() => isSecret || recorder is null || recorder.SecretInputs != secretInputs;
    }

    // A call that was cancelled can still be about to add it on the UI thread, so it is taken out there, after the call.
    private void StopListening(Action onTurnEnded) => _ = McpEndpoint.RunLastAsync(application, () => application.TurnEnded -= onTurnEnded);

    /// <summary>
    /// Waits until no turn has run for a moment. This is real time: the clock of a test stands still. At the end it asks the UI thread, which answers after
    /// what it is doing, so a long turn is not taken for rest. Then it asks the window thread, which moves some things without the UI thread.
    /// </summary>
    private async Task<bool> WaitForRestAsync(TurnCounter turns, TimeSpan time, CancellationToken cancellationToken)
    {
        var end = Environment.TickCount64 + (long)time.TotalMilliseconds;
        do
        {
            var before = turns.Count;
            await Task.Delay(s_quietTime, cancellationToken).ConfigureAwait(false);
            if (before == turns.Count
                && before == await CallAsync(_ => turns.Ask(), cancellationToken).ConfigureAwait(false)
                && !await IsMovingAsync(cancellationToken).ConfigureAwait(false))
            {
                return true;
            }
        }
        while (Environment.TickCount64 < end);
        return false;
    }

    /// <summary>Waits for the end of a turn, when the scenes have all that was sent before, and until the window shows it: the pointer is over what is shown.</summary>
    private async Task FinishTurnAsync(Window window, CancellationToken cancellationToken)
    {
        var ending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await CallAsync(
            _ =>
            {
                application.SceneIsReady += End;
                application.Ended += End;
                return true;
            },
            cancellationToken).ConfigureAwait(false);
        await ending.Task.WaitAsync(options.Patience, cancellationToken).ConfigureAwait(false);
        try
        {
            await application.WaitForFrameAsync(window).WaitAsync(s_maxTimeToRest, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // The system can hold back the frames of a window that is covered. The input still goes to it.
        }

        void End()
        {
            application.SceneIsReady -= End;
            application.Ended -= End;
            ending.TrySetResult();
        }
    }

    /// <summary>Gets whether something moves by itself. While the window thread does not answer, nobody knows, and that is no rest.</summary>
    private async Task<bool> IsMovingAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await application.IsMovingAsync().WaitAsync(s_maxTimeToRest, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return true;
        }
    }

    /// <summary>Tells what the UI thread works on while it does not answer.</summary>
    private string WriteActivity()
        => application.Changes?.GetActivity() is var (text, time)
            ? string.Create(CultureInfo.InvariantCulture, $" For {time.TotalSeconds:0.#} seconds it has worked on this: {text}.")
            : "";

    /// <summary>
    /// Runs code on the UI thread. When this does not answer in time, a call that has not begun is taken back, and never runs. So the reader knows whether
    /// something was done.
    /// </summary>
    private async Task<T> CallAsync<T>(Func<AppInspector, T> function, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        const int Waiting = 0;
        const int Begun = 1;
        const int TakenBack = 2;
        var state = Waiting;
        Task<T> call;
        try
        {
            // The caller can be the UI thread itself, for example in a test over memory. What waits or draws must not go on there.
            if (application.Dispatcher.CheckAccess())
            {
                await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
            }

            call = application.Dispatcher.InvokeAsync(() => Interlocked.CompareExchange(ref state, Begun, Waiting) == Waiting ? Call() : default!);
        }
        catch (InvalidOperationException)
        {
            throw CreateEnded();
        }

        try
        {
            // This waits for the end of the call only. What comes of it is looked at below.
            await Task.WhenAny(call).WaitAsync(options.Patience, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
        {
            var hasBegun = Interlocked.CompareExchange(ref state, TakenBack, Waiting) == Begun;
            if (exception is OperationCanceledException)
            {
                throw;
            }

            var seconds = GetSeconds(options.Patience);
            if (!hasBegun)
            {
                throw new JsonRpcException(InspectedAppErrors.NotAnswering, $"The UI thread of the app has not answered for {seconds} seconds: a handler works or hangs.{WriteActivity()} Nothing was done.");
            }

            if (!call.IsCompleted)
            {
                throw new JsonRpcException(InspectedAppErrors.Unknown, $"The call has begun, and has not ended after {seconds} seconds. The app hangs in it.{WriteActivity()} Nobody knows whether it was done, so look before you do it again.");
            }
        }

        try
        {
            return await call.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (Volatile.Read(ref state) == Waiting)
        {
            throw CreateEnded();
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or InvalidOperationException)
        {
            // The checks of the inspector. Perform finds what the code of the application throws.
            throw new JsonRpcException(InspectedAppErrors.Refused, $"{exception.GetType().Name}: {Cut(exception.Message, MaxValueLength)}");
        }
        catch (Exception exception) when (exception is not JsonRpcException)
        {
            throw CreateFailed(exception, exception.Message);
        }

        T Call()
        {
            var inspector = AppInspector.Get(application);
            try
            {
                return function(inspector);
            }
            catch (Exception exception) when (exception is not JsonRpcException && inspector.QuotesSecret(exception.Message))
            {
                throw CreateFailed(exception, message: null);
            }
        }
    }

    /// <summary>The name of a button is that of its label, which only the semantic tree knows. A panel is not in this tree.</summary>
    private static Details ReadDetails(AppInspector inspector, string node)
    {
        var target = Resolve(inspector, node);

        // A function that runs for one part can make a secret of another one.
        return inspector.Read(_ =>
        {
            var details = inspector.GetDetails(target) ?? throw CreateGone(node);
            var semantic = inspector.Capture(new SnapshotOptions { Target = target, MaxNodes = 1, MaxTextLength = MaxTextLength }).Nodes;
            var commands = inspector.GetVisual(target) is Window ? inspector.GetCommands(target) : null;
            return new Details(details, semantic.Length > 0 && semantic[0].Target == target ? semantic[0] : details.Node, commands, inspector.GetVisual(target) is TextBlock { IsTrimmed: true }, inspector.GetVisual(target) is TextBlock { Source: not null });
        });
    }

    private static NodeRef Resolve(AppInspector inspector, string node)
    {
        if (node.StartsWith('#'))
        {
            // The tree writes an id with quotes when it is not plain, and an id can have quotes itself.
            var id = node[1..];
            var nodes = inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual, MaxNodes = AllNodes }).Nodes;
            var found = nodes.Where(other => other.Id == id).Take(10).ToArray();
            if (found.Length == 0 && id is ['"', .., '"'] && id.Length > 2)
            {
                id = id[1..^1];
                found = nodes.Where(other => other.Id == id).Take(10).ToArray();
            }

            return found.Length switch
            {
                1 => found[0].Target,
                0 => throw new JsonRpcException(InspectedAppErrors.NotFound, $"There is no node with the id #{id} now. Look at the tree again."),
                _ => throw new JsonRpcException(InspectedAppErrors.NotFound, $"Several nodes have the id #{id}: {string.Join(", ", found.Select(static other => $"[{other.Target}]"))}. Use a number."),
            };
        }

        var target = ParseNode(node);
        return inspector.GetVisual(target) is null ? throw CreateGone(node) : target;
    }

    /// <summary>Reads the number of a node. Nobody knows whether it is there.</summary>
    private static NodeRef ParseNode(string node)
    {
        var dot = node.IndexOf('.');
        var version = 0;
        if (!int.TryParse(dot < 0 ? node : node.AsSpan(0, dot), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || number == 0
            || (dot >= 0 && !int.TryParse(node.AsSpan(dot + 1), NumberStyles.None, CultureInfo.InvariantCulture, out version)))
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, $"\"{node}\" is no node. Write its number such as 12, or its id such as #save.");
        }

        return new NodeRef(number, version);
    }

    private static UISnapshot CaptureAll(AppInspector inspector) => inspector.Capture(new SnapshotOptions { MaxTextLength = MaxTextLength });

    private static List<string> Compare(UISnapshot before, UISnapshot after)
    {
        var lines = before.Nodes.ToDictionary(static node => node.Target, CreateLine);
        var changes = new List<string>();
        foreach (var node in after.Nodes)
        {
            var line = CreateLine(node);
            if (!lines.Remove(node.Target, out var old))
            {
                changes.Add($"+ {line}");
            }
            else if (old != line)
            {
                changes.Add($"~ {line}");
            }
        }

        changes.AddRange(before.Nodes.Where(node => lines.ContainsKey(node.Target)).Select(static node => $"- {CreateLine(node)}"));
        return changes;
    }

    /// <summary>Keeps what is read in pages until the last page, and returns its number, or 0 when the first page is the last one.</summary>
    private long Keep(long id, object content, bool isLast)
    {
        lock (_lock)
        {
            if (isLast)
            {
                _snapshots.RemoveAll(snapshot => snapshot.Id == id);
            }
            else if (id == 0)
            {
                if (_snapshots.Count == MaxSnapshots)
                {
                    _snapshots.RemoveAt(0);
                }

                _snapshots.Add((id = ++_lastSnapshot, content));
            }

            return id;
        }
    }

    private T Find<T>(long id) where T : class
    {
        lock (_lock)
        {
            foreach (var snapshot in _snapshots)
            {
                if (snapshot.Id == id && snapshot.Content is T content)
                {
                    return content;
                }
            }
        }

        throw new JsonRpcException(InspectedAppErrors.Expired, "This snapshot is gone. Read again from the start.");
    }

    private static NodeInfo CreateInfo(UINode node) => new(
        node.Target.ToString(),
        node.Parent,
        node.Number,
        node.Type,
        node.Role.ToString(),
        CreateBox(node.Bounds),
        CreateLine(node),
        node.Actions == SemanticActions.None ? "" : node.Actions.ToString(),
        Cut(node.Id, MaxTextLength),
        Cut(node.Name, MaxTextLength),
        Cut(node.Value, MaxTextLength),
        IsCut: node.IsCut);

    /// <summary>Creates a node for a program. It has at most <see cref="MaxNodeBytes"/> of text, and the value comes last because it is the longest one.</summary>
    private static NodeInfo CreateWholeInfo(UINode node)
    {
        var rest = MaxNodeBytes;
        var (id, name, help, error, value) = (Fit(node.Id), Fit(node.Name), Fit(node.Help), Fit(node.Error), Fit(node.Value));
        return new NodeInfo(
            node.Target.ToString(),
            node.Parent,
            node.Number,
            node.Type,
            node.Role.ToString(),
            CreateBox(node.Bounds),
            "",
            node.Actions == SemanticActions.None ? "" : node.Actions.ToString(),
            id,
            name,
            value,
            new NodeSemantics(
                node.States == SemanticStates.None ? null : node.States.ToString(),
                node.Toggle == SemanticToggle.None ? null : node.Toggle.ToString(),
                node.IsVisible,
                node.IsSecret,
                node.Range is { } range ? new NodeRange(GetNumber(range.Value), GetNumber(range.Minimum), GetNumber(range.Maximum), GetNumber(range.Step)) : null,
                node.Selection?.Start,
                node.Selection?.Length,
                node.Position?.Index,
                node.Position?.Count,
                node.ItemCount,
                help,
                error,
                GetText(node.LabeledBy),
                node.Level),
            node.IsCut);

        string? Fit(string? text)
        {
            if (text is null)
            {
                return null;
            }

            // A character has at most six bytes.
            if (GetSize(text) > rest)
            {
                text = Cut(text, Math.Max(1, rest / 6))!;
            }

            rest = Math.Max(0, rest - GetSize(text));
            return text;
        }
    }

    private static string CreateLine(UINode node) => Cut(node.ToString(), MaxLineLength)!;

    private static int GetSize(NodeInfo node)
        => 300 + GetSize(node.Type) + GetSize(node.Line) + GetSize(node.Actions) + GetSize(node.Id) + GetSize(node.Name) + GetSize(node.Value)
            + (node.Semantics is { } semantics ? 300 + GetSize(semantics.Help) + GetSize(semantics.Error) : 0);

    /// <summary>Gets the bytes of a text in JSON, or a few more: a character that is escaped needs six.</summary>
    private static int GetSize(string? text)
    {
        var size = 3;
        foreach (var character in text ?? "")
        {
            size += character is >= ' ' and < '\x7f' and not ('"' or '\\' or '<' or '>' or '&' or '\'' or '+' or '`') ? 1 : 6;
        }

        return size;
    }

    private static string? GetText(NodeRef node) => node.IsNone ? null : node.ToString();

    /// <summary>Each window counts its own scenes, so with several windows one number does not tell whether something has changed.</summary>
    private static string GetScene(UISnapshot snapshot) => snapshot.Windows is [var only]
        ? only.Scene.ToString(CultureInfo.InvariantCulture)
        : string.Join(", ", snapshot.Windows.Select(static window => string.Create(CultureInfo.InvariantCulture, $"{window.Scene} of [{window.Target}]")));

    private static bool Matches(NodeFilter filter, UINode node) => filter.Matches(node.Role.ToString(), node.Name, node.Id, node.Type, node.Value);

    private static Box CreateBox(RectF64 bounds) => new(GetNumber(bounds.Left), GetNumber(bounds.Top), GetNumber(bounds.Width), GetNumber(bounds.Height));

    // JSON has no infinity.
    private static double GetNumber(double value) => double.IsFinite(value) ? value : 0;

    internal static string? Cut(string? text, int length)
    {
        if (text is null || text.Length <= length)
        {
            return text;
        }

        return string.Concat(text.AsSpan(0, char.IsHighSurrogate(text[length - 1]) ? length - 1 : length), "…");
    }

    private static string GetSeconds(TimeSpan time) => time.TotalSeconds.ToString(CultureInfo.InvariantCulture);

    private static JsonRpcException CreateNoWindow(IReadOnlyList<SnapshotWindow> windows) => new(
        InspectedAppErrors.NotFound,
        windows.Count == 0 ? "No window is open." : $"Several windows are open: {string.Join(", ", windows.Select(static window => $"[{window.Target}]"))}. Name one of them as the node.");

    /// <summary>Any handler can quote a secret, such as that of a button beside a password box.</summary>
    private static JsonRpcException CreateFailed(AppInspector inspector, Exception exception) => CreateFailed(exception, inspector.QuotesSecret(exception.Message) ? null : exception.Message);

    private static JsonRpcException CreateFailed(Exception exception, string? message)
        => new(
            InspectedAppErrors.Failed,
            $"The code of the app has thrown {exception.GetType().Name}{(message is null ? ". The message is not told, because it can have the text of a secret." : $": {Cut(message, MaxValueLength)}")} A part can be done, so look before you do it again.");

    private static JsonRpcException CreateGone(string node) => new(InspectedAppErrors.NotFound, $"{node} is not there any more. Look at the tree again.");

    private static JsonRpcException CreateEnded() => new(JsonRpcErrorCodes.Unavailable, "The app has ended.");

    private sealed record Tree(ImmutableArray<UINode> Nodes, string Scene, int Omitted, WindowInfo[] Windows, NodeRef Revealed);

    private sealed record Details(VisualDetails Visual, UINode Node, IReadOnlyList<CommandInfo>? Commands, bool IsCutOff, bool HasTextSource);

    /// <summary>An event of the pointer or a key, or otherwise a text.</summary>
    private readonly record struct ProgramInput(InputEvent? Input, TextInputEvent Text)
    {
        public static implicit operator ProgramInput(InputEvent input) => new(input, default);

        public static implicit operator ProgramInput(TextInputEvent text) => new(null, text);
    }

    /// <summary>Counts the turns of the UI thread, but not those that only ask for the number.</summary>
    private sealed class TurnCounter
    {
        private int _count;
        private bool _isAsked;

        public int Count => Volatile.Read(ref _count);

        /// <summary>Gets the number on the UI thread.</summary>
        public int Ask()
        {
            _isAsked = true;
            return _count;
        }

        public void OnTurnEnded()
        {
            if (!_isAsked)
            {
                Interlocked.Increment(ref _count);
            }

            _isAsked = false;
        }
    }
}
