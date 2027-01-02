// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Mcp;

namespace Videos.Driving;

/// <summary>Uses a window as a person does, through the connection of one agent.</summary>
internal sealed class Hand(IInspectedApp client, string window, CancellationToken cancellationToken)
{
    private static readonly TimeSpan s_look = TimeSpan.FromMilliseconds(8);
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(4);

    public Task ClickAsync(Target target, int count = 1) => PlayAsync(new Gesture().Click(target, count));

    public Task MoveAsync(Target target) => PlayAsync(new Gesture().Move(target));

    /// <summary>Drags something to another place.</summary>
    public Task DragAsync(Target from, Target to) => PlayAsync(new Gesture().Press(from).Move(to).Release());

    public Task WheelAsync(Target target, double delta, int count = 1) => PlayAsync(new Gesture().Wheel(target, delta, count));

    public Task TypeAsync(string text) => PlayAsync(new Gesture().Type(text));

    public Task KeyAsync(string key, int count = 1) => PlayAsync(new Gesture().Key(key, count));

    /// <inheritdoc cref="Gesture.Drag"/>
    public Task DragAsync(Target start, params ReadOnlySpan<(double X, double Y)> way) => PlayAsync(new Gesture().Drag(start, way));

    public Task WaitAsync(double seconds) => Task.Delay(TimeSpan.FromSeconds(seconds), cancellationToken);

    /// <summary>Plays a gesture, and returns when its last step is done. The app can go on to move then.</summary>
    /// <exception cref="VideosException">A target is not there, or the app has refused a step.</exception>
    public async Task PlayAsync(Gesture gesture)
    {
        var steps = new List<InputStep>();
        var nodes = new Dictionary<Target, NodeInfo>();
        foreach (var (target, step) in gesture.Steps)
        {
            steps.Add(target is null ? step : await PlaceAsync(target, step, nodes));
        }

        var request = new InputRequest(InputKind.Steps, window, Steps: steps, Pace: InputPace.Person);
        var before = await GetLastStartAsync();

        // The answer comes when the app is at rest, and after a second when something always moves. A recording cannot wait for this, so the call ends with its last step.
        using var end = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var call = client.InputAsync(request, end.Token);
        while (!call.IsCompleted)
        {
            if (await GetLastAsync() is { End: not null } last && last.Start > before)
            {
                // Without a button down at the end of each gesture, nothing of it is taken back.
                await end.CancelAsync();
                break;
            }

            await Task.Delay(s_look, cancellationToken);
        }

        try
        {
            var result = await call;
            if (!result.IsDone || result.StepsDone is not null)
            {
                throw new VideosException($"The app has not done all of a gesture. {result.Note}");
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
        }
        catch (JsonRpcException exception) when (exception.Code != InspectedAppErrors.NotFound && end.IsCancellationRequested)
        {
            // The app tells in this way that the call has ended.
        }
        catch (JsonRpcException exception)
        {
            throw new VideosException($"The app has refused a gesture: {exception.Message}", exception);
        }
    }

    /// <summary>Sets or presses something directly, without the pointer, such as to bring the app into the state in which a video begins.</summary>
    public async Task ActAsync(Target target, string action, string? value = null)
    {
        var node = await FindAsync(target);
        await client.ActAsync(new ActRequest(node.Node, action, value), cancellationToken);
    }

    /// <summary>Gives a property another value, such as the place to which something is scrolled.</summary>
    public Task SetAsync(Target target, string property, string value) => ChangeAsync(target, property, value, PropertyChange.Set);

    /// <summary>Gives a property another value whatever it follows, such as to hide a panel that takes room from what a video shows.</summary>
    public Task OverrideAsync(Target target, string property, string value) => ChangeAsync(target, property, value, PropertyChange.Override);

    /// <summary>Changes the theme, the accent or another part of the look.</summary>
    public Task LookAsync(LookRequest request) => client.LookAsync(request, cancellationToken);

    /// <summary>Waits until something is there.</summary>
    public Task<NodeInfo> WaitForAsync(Target target) => FindAsync(target);

    /// <summary>Gets the place and the size of something in the window.</summary>
    public async Task<Box> GetBoundsAsync(Target target) => (await FindAsync(target)).Bounds;

    private async Task ChangeAsync(Target target, string property, string value, string change)
    {
        var node = await FindAsync(target);
        await client.SetPropertyAsync(new PropertyRequest(node.Node, property, value, change), cancellationToken);
    }

    private async Task<InputStep> PlaceAsync(Target target, InputStep step, Dictionary<Target, NodeInfo> nodes)
    {
        var key = target.At(0, 0).Plus(-target.Offset.X, -target.Offset.Y);
        if (!nodes.TryGetValue(key, out var node))
        {
            nodes[key] = node = await FindAsync(target);
        }

        return target.Character is { } index
            ? step with { Node = node.Node, Index = index }
            : step with { X = node.Bounds.X + (node.Bounds.Width * target.Place.X) + target.Offset.X, Y = node.Bounds.Y + (node.Bounds.Height * target.Place.Y) + target.Offset.Y };
    }

    private async Task<NodeInfo> FindAsync(Target target)
    {
        var end = DateTime.UtcNow + s_patience;
        while (true)
        {
            var page = target.Filter is null
                ? await client.GetTreeAsync(new TreeQuery(window, MaxNodes: 1), cancellationToken)
                : await client.GetTreeAsync(new TreeQuery(window, Filter: target.Filter, IsVisual: target.Filter.NeedsVisualTree), cancellationToken);

            // A filter finds a part of a name. A node with the whole name is meant rather than another one.
            var name = target.Filter?.Name ?? target.Filter?.Text;
            var exact = name is null ? [] : page.Nodes.Where(node => name.Equals(node.Name, StringComparison.OrdinalIgnoreCase)).ToArray();
            var found = exact.Length > target.Index && exact.Length > 0 ? exact : page.Nodes;
            var index = target.Index < 0 ? found.Count + target.Index : target.Index;
            if (index >= 0 && index < found.Count)
            {
                return found[index];
            }

            if (DateTime.UtcNow > end)
            {
                throw new VideosException(string.Create(CultureInfo.InvariantCulture, $"There is no {target} in the window. The command inspect shows what is there."));
            }

            await Task.Delay(30, cancellationToken);
        }
    }

    private async Task<AgentStep?> GetLastAsync()
    {
        var list = await client.GetAgentsAsync(cancellationToken);
        return list.Agents.FirstOrDefault(entry => entry.Agent.Number == list.Own)?.Steps.LastOrDefault();
    }

    private async Task<long> GetLastStartAsync() => (await GetLastAsync())?.Start ?? 0;
}
