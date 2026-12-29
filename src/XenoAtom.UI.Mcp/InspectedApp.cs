// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Mcp;

/// <summary>Answers one reader. Only what needs the UI thread runs there: waiting, comparing and making a PNG do not.</summary>
internal sealed class InspectedApp(Application application, McpEndpointOptions options, string instance) : IInspectedApp
{
    // A message has at most 64 KiB. A character can need 6 bytes in JSON.
    private const int MaxPageBytes = 52 * 1024;
    private const int BytesOfCharacter = 6;
    private const int MaxTextLength = 400;
    private const int MaxLineLength = 1500;
    private const int MaxValueLength = 1500;
    private const int PartLength = 32 * 1024;

    // A reader asks for pages one after the other, so a few snapshots are enough.
    private const int MaxSnapshots = 4;
    private const int MaxChanges = 40;
    private const int MaxNodesForId = 1_000_000;

    private static readonly TimeSpan s_quietTime = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan s_maxTimeToRest = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan s_maxTimeToDraw = TimeSpan.FromSeconds(20);

    // Pictures need the most memory. The same reader gets one after the other.
    private readonly SemaphoreSlim _drawing = new(1);
    private readonly Lock _lock = new();
    private readonly Queue<(long Id, object Content)> _snapshots = new();
    private long _lastSnapshot;

    public Task<AppInfo> GetInfoAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(new AppInfo(instance, McpEndpoint.GetName(application), Environment.ProcessId, options.IsReadOnly));

    public async Task<NodePage> GetTreeAsync(TreeQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(query.Skip);
        ArgumentOutOfRangeException.ThrowIfNegative(query.MaxNodes);
        var (id, snapshot) = query.Snapshot != 0
            ? (query.Snapshot, Find<UISnapshot>(query.Snapshot))
            : Keep(await CallAsync(inspector => inspector.Capture(new SnapshotOptions
            {
                Tree = query.IsVisual ? SnapshotTree.Visual : SnapshotTree.Semantic,
                Target = query.Root is null ? default : Resolve(inspector, query.Root),
                MaxNodes = query.MaxNodes,
                MaxTextLength = MaxTextLength,
            }), cancellationToken).ConfigureAwait(false));

        var nodes = new List<NodeInfo>();
        var size = 0;
        for (var i = query.Skip; i < snapshot.Nodes.Length; i++)
        {
            var node = CreateInfo(snapshot.Nodes[i]);
            size += GetSize(node);
            if (nodes.Count > 0 && size > MaxPageBytes)
            {
                break;
            }

            nodes.Add(node);
        }

        return new NodePage(id, GetScene(snapshot), nodes, snapshot.Nodes.Length, snapshot.OmittedVisuals);
    }

    public async Task<DetailPage> GetDetailsAsync(DetailQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(query.Skip);
        var (id, details) = query.Snapshot != 0
            ? (query.Snapshot, Find<VisualDetails>(query.Snapshot))
            : Keep(await CallAsync(inspector => inspector.GetDetails(Resolve(inspector, query.Node)) ?? throw CreateGone(query.Node), cancellationToken).ConfigureAwait(false));

        var node = CreateInfo(details.Node);
        var styles = details.Styles.Select(static style => $"{style.Name} from [{style.SetBy}]").ToArray();
        var size = GetSize(node) + styles.Sum(static style => style.Length * BytesOfCharacter);
        var properties = new List<PropertyInfo>();
        for (var i = query.Skip; i < details.Properties.Length; i++)
        {
            var property = details.Properties[i];
            var info = new PropertyInfo(property.Name, property.Type, property.CanSet, property.IsBound, Cut(property.Value, MaxValueLength));
            size += 100 + ((info.Name.Length + info.Type.Length + (info.Value?.Length ?? 0)) * BytesOfCharacter);
            if (properties.Count > 0 && size > MaxPageBytes)
            {
                break;
            }

            properties.Add(info);
        }

        return new DetailPage(
            id,
            node,
            details.FullType,
            GetNumber(details.Hints.Natural.Width),
            GetNumber(details.Hints.Natural.Height),
            CreateBox(details.VisibleBounds),
            details.Theme,
            styles,
            properties,
            details.Properties.Length,
            details.DisabledBy.IsNone ? null : details.DisabledBy.ToString(),
            details.Renderer);
    }

    public async IAsyncEnumerable<CapturePart> CaptureAsync(CaptureRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        PictureResult picture;
        byte[] data;
        await _drawing.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            (picture, data) = await DrawAsync(request, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _drawing.Release();
        }

        var bitmap = picture.Bitmap!;
        yield return new CapturePart(default, new CaptureInfo(picture.Scene, bitmap.Width, bitmap.Height, picture.Origin.X, picture.Origin.Y, picture.Scale, picture.IsCut, data.Length));
        for (var start = 0; start < data.Length; start += PartLength)
        {
            yield return new CapturePart(data.AsMemory(start, Math.Min(PartLength, data.Length - start)));
        }
    }

    public Task<ActResult> ActAsync(ActRequest request, CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<SemanticActions>(request.Action, ignoreCase: true, out var action))
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, $"There is no action \"{request.Action}\". The actions are {string.Join(", ", Enum.GetNames<SemanticActions>().Skip(1))}.");
        }

        return ChangeAsync(inspector => inspector.Perform(Resolve(inspector, request.Node), action, request.Value, ActionOrigin.Agent), cancellationToken);
    }

    public Task<ActResult> SetPropertyAsync(PropertyRequest request, CancellationToken cancellationToken = default)
        => ChangeAsync(inspector => inspector.SetProperty(Resolve(inspector, request.Node), request.Property, request.Value), cancellationToken);

    private async Task<(PictureResult Picture, byte[] Data)> DrawAsync(CaptureRequest request, CancellationToken cancellationToken)
    {
        var (inspector, picture) = await CallAsync(inspector => (inspector, CreatePictureRequest(inspector, request)), cancellationToken).ConfigureAwait(false);
        PictureResult result;
        try
        {
            result = await inspector.RenderAsync(picture, cancellationToken).WaitAsync(s_maxTimeToDraw, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            throw new JsonRpcException(InspectedAppErrors.NotAnswering, $"There was no picture after {GetSeconds(s_maxTimeToDraw)} seconds. The app always changes something, or its UI thread hangs.");
        }
        catch (ArgumentException exception)
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, exception.Message);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested && exception is InvalidOperationException or OperationCanceledException)
        {
            throw CreateEnded();
        }

        return result.Status switch
        {
            PictureStatus.Ready => (result, result.Bitmap!.Encode(new PngEncodeOptions())),
            PictureStatus.NotVisible => throw new JsonRpcException(InspectedAppErrors.Refused, "Nothing of it can be seen: it is hidden, outside of the window, or cut off by something around it. Take a picture of the window, or look at its bounds."),
            PictureStatus.Gone => throw CreateGone(request.Node ?? "the window"),
            _ => throw new JsonRpcException(InspectedAppErrors.NotFound, "The window has not drawn anything yet. Ask again."),
        };
    }

    /// <summary>A picture that would have too many pixels gets a smaller scale.</summary>
    private static PictureRequest CreatePictureRequest(AppInspector inspector, CaptureRequest request)
    {
        var target = request.Node is null ? default : Resolve(inspector, request.Node);
        var snapshot = inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual, Target = target, MaxNodes = 1 });
        if (snapshot.Windows.Length != 1)
        {
            throw new JsonRpcException(
                InspectedAppErrors.NotFound,
                snapshot.Windows.Length == 0 ? "No window is open." : $"Several windows are open: {string.Join(", ", snapshot.Windows.Select(static window => $"[{window.Target}]"))}. Name one of them as the node.");
        }

        var window = snapshot.Windows[0];
        var size = window.Size;
        if (request.Region is { } region)
        {
            size = new SizeF64(Math.Min(size.Width, region.Width), Math.Min(size.Height, region.Height));
        }
        else if (!target.IsNone && snapshot.Nodes.Length > 0)
        {
            var bounds = snapshot.Nodes[0].Bounds;
            size = new SizeF64(Math.Min(size.Width, bounds.Width + (2 * PictureRequest.DefaultPadding)), Math.Min(size.Height, bounds.Height + (2 * PictureRequest.DefaultPadding)));
        }

        var scale = request.Scale == 0 ? window.Scale : request.Scale;
        var maxPixels = Math.Min(request.MaxPixels <= 0 ? CaptureRequest.DefaultMaxPixels : request.MaxPixels, PictureRequest.MaxPixels);

        // The edges are rounded to whole pixels, so there is a little room.
        if ((size.Width * scale + 2) * (size.Height * scale + 2) > maxPixels)
        {
            scale = Math.Min(scale, Math.Sqrt(maxPixels / (size.Width * size.Height)) * 0.98);
        }

        return new PictureRequest
        {
            Target = target.IsNone ? window.Target : target,
            Region = request.Region is { } part ? new RectF64(part.X, part.Y, part.Width, part.Height) : null,
            Scale = scale,
            ShowNumbers = request.ShowNumbers,
        };
    }

    /// <summary>Changes something, waits until the application is at rest, and compares the trees.</summary>
    private async Task<ActResult> ChangeAsync(Func<AppInspector, bool> change, CancellationToken cancellationToken)
    {
        if (options.IsReadOnly)
        {
            throw new JsonRpcException(InspectedAppErrors.ReadOnly, "This app only lets you look. It has started its endpoint with IsReadOnly.");
        }

        var turns = 0;
        var firstTurn = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnTurnEnded()
        {
            Interlocked.Increment(ref turns);
            firstTurn.TrySetResult();
        }

        var (isDone, before) = await CallAsync(
            inspector =>
            {
                var before = CaptureAll(inspector);
                inspector.TurnEnded += OnTurnEnded;
                try
                {
                    return (change(inspector), before);
                }
                catch
                {
                    inspector.TurnEnded -= OnTurnEnded;
                    throw;
                }
            },
            cancellationToken).ConfigureAwait(false);

        // The change is made. From here on nothing says that it was not, also when the application hangs or ends.
        var isQuiet = false;
        try
        {
            isQuiet = await WaitForRestAsync(firstTurn.Task, () => Volatile.Read(ref turns), cancellationToken).ConfigureAwait(false);
            var after = await CallAsync(
                inspector =>
                {
                    inspector.TurnEnded -= OnTurnEnded;
                    return CaptureAll(inspector);
                },
                cancellationToken).ConfigureAwait(false);
            var changes = Compare(before, after);
            return new ActResult(isDone, isQuiet, GetScene(after), changes.Take(MaxChanges).ToArray(), Math.Max(0, changes.Count - MaxChanges));
        }
        catch (JsonRpcException exception) when (exception.Code == JsonRpcErrorCodes.Unavailable)
        {
            return new ActResult(isDone, IsQuiet: true, GetScene(before), ["The app has ended."], 0);
        }
        catch (JsonRpcException exception) when (isDone)
        {
            throw new JsonRpcException(InspectedAppErrors.Unknown, $"It was done, but then: {exception.Message}");
        }
    }

    /// <summary>Waits until no turn has run for a moment. This is real time: the clock of a test stands still.</summary>
    private async Task<bool> WaitForRestAsync(Task firstTurn, Func<int> getTurns, CancellationToken cancellationToken)
    {
        try
        {
            await firstTurn.WaitAsync(options.Patience, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // The next call says that the application hangs.
            return false;
        }

        var end = Environment.TickCount64 + (long)s_maxTimeToRest.TotalMilliseconds;
        while (Environment.TickCount64 < end)
        {
            var turns = getTurns();
            await Task.Delay(s_quietTime, cancellationToken).ConfigureAwait(false);
            if (turns == getTurns())
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Runs code on the UI thread. When this does not answer in time, a call that has not begun is taken back, and never runs. So the reader knows whether
    /// something was done.
    /// </summary>
    private async Task<T> CallAsync<T>(Func<AppInspector, T> function, CancellationToken cancellationToken)
    {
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

            call = application.Dispatcher.InvokeAsync(() => Interlocked.CompareExchange(ref state, Begun, Waiting) == Waiting ? function(AppInspector.Get(application)) : default!);
        }
        catch (InvalidOperationException)
        {
            throw CreateEnded();
        }

        try
        {
            return await call.WaitAsync(options.Patience, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!call.IsCompleted)
        {
            var hasBegun = Interlocked.CompareExchange(ref state, TakenBack, Waiting) == Begun;
            if (exception is not TimeoutException)
            {
                throw;
            }

            var seconds = GetSeconds(options.Patience);
            throw hasBegun
                ? new JsonRpcException(InspectedAppErrors.Unknown, $"The call has begun, and has not ended after {seconds} seconds. The app hangs in it. Nobody knows whether it was done, so look before you do it again.")
                : new JsonRpcException(InspectedAppErrors.NotAnswering, $"The UI thread of the app has not answered for {seconds} seconds: a handler works or hangs. Nothing was done.");
        }
        catch (Exception exception) when (exception is not (JsonRpcException or OperationCanceledException))
        {
            // The checks of the inspector, or the code of the application that has run in the call
            throw new JsonRpcException(InspectedAppErrors.Refused, $"{exception.GetType().Name}: {Cut(exception.Message, MaxValueLength)}");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw CreateEnded();
        }
    }

    private static NodeRef Resolve(AppInspector inspector, string node)
    {
        if (node.StartsWith('#'))
        {
            var id = node.AsSpan(1).Trim('"').ToString();
            var found = inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual, MaxNodes = MaxNodesForId }).Nodes.Where(other => other.Id == id).Take(10).ToArray();
            return found.Length switch
            {
                1 => found[0].Target,
                0 => throw new JsonRpcException(InspectedAppErrors.NotFound, $"There is no node with the id #{id} now. Look at the tree again."),
                _ => throw new JsonRpcException(InspectedAppErrors.NotFound, $"Several nodes have the id #{id}: {string.Join(", ", found.Select(static other => $"[{other.Target}]"))}. Use a number."),
            };
        }

        var dot = node.IndexOf('.');
        var version = 0;
        if (!int.TryParse(dot < 0 ? node : node.AsSpan(0, dot), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || number == 0
            || (dot >= 0 && !int.TryParse(node.AsSpan(dot + 1), NumberStyles.None, CultureInfo.InvariantCulture, out version)))
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, $"\"{node}\" is no node. Write its number such as 12, or its id such as #save.");
        }

        var target = new NodeRef(number, version);
        return inspector.GetVisual(target) is null ? throw CreateGone(node) : target;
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

    private (long Id, T Content) Keep<T>(T content) where T : class
    {
        lock (_lock)
        {
            if (_snapshots.Count == MaxSnapshots)
            {
                _snapshots.Dequeue();
            }

            _snapshots.Enqueue((++_lastSnapshot, content));
            return (_lastSnapshot, content);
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
        node.Id,
        Cut(node.Name, MaxTextLength),
        Cut(node.Value, MaxTextLength));

    private static string CreateLine(UINode node) => Cut(node.ToString(), MaxLineLength)!;

    private static int GetSize(NodeInfo node)
        => 300 + ((node.Type.Length + node.Line.Length + node.Actions.Length + (node.Id?.Length ?? 0) + (node.Name?.Length ?? 0) + (node.Value?.Length ?? 0)) * BytesOfCharacter);

    private static long GetScene(UISnapshot snapshot) => snapshot.Windows.IsEmpty ? 0 : snapshot.Windows.Max(static window => window.Scene);

    private static Box CreateBox(RectF64 bounds) => new(GetNumber(bounds.Left), GetNumber(bounds.Top), GetNumber(bounds.Width), GetNumber(bounds.Height));

    // JSON has no infinity.
    private static double GetNumber(double value) => double.IsFinite(value) ? value : 0;

    private static string? Cut(string? text, int length)
    {
        if (text is null || text.Length <= length)
        {
            return text;
        }

        return string.Concat(text.AsSpan(0, char.IsHighSurrogate(text[length - 1]) ? length - 1 : length), "…");
    }

    private static string GetSeconds(TimeSpan time) => time.TotalSeconds.ToString(CultureInfo.InvariantCulture);

    private static JsonRpcException CreateGone(string node) => new(InspectedAppErrors.NotFound, $"{node} is not there any more. Look at the tree again.");

    private static JsonRpcException CreateEnded() => new(JsonRpcErrorCodes.Unavailable, "The app has ended.");
}
