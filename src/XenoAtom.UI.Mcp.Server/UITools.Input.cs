// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Accessibility;

namespace XenoAtom.UI.Mcp.Server;

// What an agent does with the pointer and the keyboard, and who it is.
partial class UITools
{
    private const int MaxOthers = 8;

    private static readonly string[] s_inputKinds = [InputKind.Hover, InputKind.Click, InputKind.Drag, InputKind.Wheel, InputKind.Key, InputKind.Text, InputKind.Steps, InputKind.Files];
    private static readonly string[] s_stepKinds =
    [
        InputStepKind.Move, InputStepKind.Press, InputStepKind.Release, InputStepKind.Click, InputStepKind.KeyDown, InputStepKind.KeyUp, InputStepKind.Key, InputStepKind.Text,
        InputStepKind.Wheel, InputStepKind.Wait,
    ];

    private static readonly string[] s_ways = [ActWay.Pointer, ActWay.Direct];
    private static readonly string[] s_paces = [InputPace.Person, InputPace.Fast, InputPace.Now];
    private static readonly string[] s_pointers = ["Mouse", "Touch", "Pen"];

    // An app has the name that it was told last. An old one knows no names, and has an empty one here.
    private readonly ConditionalWeakTable<IInspectedApp, string> _introduced = [];
    private volatile string? _name;

    /// <summary>
    /// Gets or sets the name of the program that the agent runs in, as an MCP client tells it. The user reads it beside the pointer of the agent in an app, until the agent gives
    /// a better one with <c>app_list</c>.
    /// </summary>
    public string? ClientName { get; set; }

    /// <summary>Tells an app who uses it, once for each connection and each name.</summary>
    private async Task<IInspectedApp> IntroduceAsync(Task<IInspectedApp> connecting, CancellationToken cancellationToken)
    {
        var app = await connecting.ConfigureAwait(false);
        var name = _name ?? ClientName ?? "Agent";
        if (_introduced.TryGetValue(app, out var known) && (known == name || known.Length == 0))
        {
            return app;
        }

        try
        {
            await app.IntroduceAsync(new AgentRequest(name), cancellationToken).ConfigureAwait(false);
            _introduced.AddOrUpdate(app, name);
        }
        catch (JsonRpcException exception) when (exception.Code == JsonRpcErrorCodes.MethodNotFound)
        {
            _introduced.AddOrUpdate(app, "");
        }

        return app;
    }

    /// <summary>Tells how the user sees this agent, and who else is connected.</summary>
    private static async Task<string> DescribeAgentsAsync(IInspectedApp app, CancellationToken cancellationToken)
    {
        AgentList list;
        try
        {
            list = await app.GetAgentsAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (JsonRpcException exception) when (exception.Code == JsonRpcErrorCodes.MethodNotFound)
        {
            return "";
        }

        var text = new StringBuilder();
        if (list.Agents.FirstOrDefault(entry => entry.Agent.Number == list.Own) is { Agent: var own })
        {
            text.Append("\n  You are ").Append(Describe(own)).Append(own.HasPointer ? ", and the user sees your pointer." : ".");
        }

        var others = list.Agents.Where(entry => entry.Agent.Number != list.Own && entry.Agent.Name.Length > 0).ToArray();
        foreach (var other in others.Take(MaxOthers))
        {
            text.Append("\n  Also connected: ").Append(Describe(other.Agent));
            if (other.Steps is [.., var last])
            {
                text.Append(last.End is null ? ", now: " : ", last: ").Append(last.What).Append(last.Node is null ? "" : $" [{last.Node}]");
            }
        }

        return text.Append(others.Length > MaxOthers ? string.Create(CultureInfo.InvariantCulture, $"\n  … {others.Length - MaxOthers} more are connected") : "").ToString();

        static string Describe(AgentInfo agent) => agent.IsPerson ? $"\"{agent.Name}\", which a person uses" : $"\"{agent.Name}\"{(agent.ColorName.Length == 0 ? "" : $" ({agent.ColorName})")}";
    }

    private async Task<string> ActAsync(UIToolArguments arguments, CancellationToken cancellationToken)
    {
        var node = arguments.GetRequiredText("node");
        var action = arguments.GetRequiredText("action").Replace("_", "", StringComparison.Ordinal);
        if (action.Equals("fill", StringComparison.OrdinalIgnoreCase))
        {
            action = nameof(SemanticActions.SetValue);
        }

        var way = GetName(arguments, "way", s_ways) ?? ActWay.Pointer;
        var pace = GetName(arguments, "pace", s_paces);
        var (entry, app) = await ConnectToAsync(arguments, cancellationToken).ConfigureAwait(false);
        var value = arguments.GetText("value");
        var probe = await ProbeAsync(app, new ProbeRequest(node, HasLocator: true), cancellationToken).ConfigureAwait(false);

        // The number is always the same node. An id can go over to another one, such as a field for a password.
        var result = await RecordAsync(
            entry,
            () => app.ActAsync(new ActRequest(probe?.Node ?? node, action, value, way, pace), cancellationToken),
            result => TestWriter.WriteAction(probe?.Locator, action, value, result?.IsSecret ?? false, result?.Way == ActWay.Pointer)).ConfigureAwait(false);
        return Write(result, result.Way != ActWay.Pointer ? "Done." : action.Equals(nameof(SemanticActions.SetValue), StringComparison.OrdinalIgnoreCase) ? "Done. It was written with the keyboard." : "Done. It was a click.", result.IsDone ? "" : $"It was not done: {await FindReasonAsync().ConfigureAwait(false)}");

        async Task<string> FindReasonAsync()
        {
            var now = await app.ProbeAsync(new ProbeRequest(node), cancellationToken).ConfigureAwait(false);
            return !now.IsShown ? "nobody can see the node, or it is gone."
                : !now.IsEnabled ? "the node is disabled. ui_get tells what turns it off."
                : "the node refuses, for example because it does not have this action or the value is wrong. ui_get tells its actions.";
        }
    }

    private async Task<string> InputAsync(UIToolArguments arguments, CancellationToken cancellationToken)
    {
        _ = arguments.GetRequiredText("kind");
        var (key, modifiers) = KeyNames.Read(arguments.GetText("key"), arguments.GetText("modifiers"));
        var request = new InputRequest(
            GetName(arguments, "kind", s_inputKinds)!,
            arguments.GetText("node"),
            arguments.GetNumber("x"),
            arguments.GetNumber("y"),
            arguments.GetNumber("to_x"),
            arguments.GetNumber("to_y"),
            arguments.GetNumber("delta_x") ?? 0,
            arguments.GetNumber("delta_y") ?? 0,
            arguments.GetCount("count", 1, InputRequest.MaxCount),
            key,
            modifiers,
            arguments.GetText("button"),
            arguments.GetText("text"),
            Pace: GetName(arguments, "pace", s_paces),
            Pointer: GetName(arguments, "pointer", s_pointers));
        if (request.Kind == InputKind.Files)
        {
            // The app can have another folder than the agent, so it gets full paths.
            request = request with { Text = string.Join('\n', arguments.GetTexts("files").Select(Path.GetFullPath)) };
        }
        else if (arguments.Has("files"))
        {
            throw new UIToolException("Files belong to the kind files.");
        }

        if (arguments.GetText("to") is { } target)
        {
            if (request.Kind != InputKind.Drag || request.ToX is not null || request.ToY is not null)
            {
                throw new UIToolException("\"to\" is the node where a drag ends, without \"to_x\" and \"to_y\".");
            }

            // An x and y without a node is a place in the window, as for the other kinds.
            var start = new InputStep(InputStepKind.Press, request.X is null ? request.Node : null, request.X, request.Y, Button: request.Button, Modifiers: request.Modifiers);
            var end = new InputStep(InputStepKind.Release, target, Button: request.Button, Modifiers: request.Modifiers);
            var drag = new InputRequest(InputKind.Steps, request.Node, Steps: [start, end], Pace: request.Pace, Pointer: request.Pointer);
            return await PlayAsync(arguments, drag, cancellationToken).ConfigureAwait(false);
        }

        if (request.Kind == InputKind.Steps)
        {
            var steps = arguments.GetObjects("steps").Select(CreateStep).ToArray();
            return await PlayAsync(arguments, request with { Steps = steps }, cancellationToken).ConfigureAwait(false);
        }

        if (arguments.Has("steps"))
        {
            throw new UIToolException("Steps belong to the kind steps.");
        }

        var (entry, app) = await ConnectToAsync(arguments, cancellationToken).ConfigureAwait(false);
        var isForKeyboard = request.Kind is InputKind.Key or InputKind.Text;
        var place = !isForKeyboard && request is { X: { } x, Y: { } y } ? new Place(x, y) : null;
        var probe = await ProbeAsync(app, new ProbeRequest(request.Node, place, HasLocator: true), cancellationToken).ConfigureAwait(false);
        var window = await FindWindowAsync(app, probe, cancellationToken).ConfigureAwait(false);
        var result = await RecordAsync(
            entry, () => app.InputAsync(request, cancellationToken), result => TestWriter.WriteInput(request, probe, window, result?.IsSecret ?? true)).ConfigureAwait(false);
        return WriteInput(result);
    }

    /// <summary>Does the steps of a gesture.</summary>
    private async Task<string> PlayAsync(UIToolArguments arguments, InputRequest request, CancellationToken cancellationToken)
    {
        var (entry, app) = await ConnectToAsync(arguments, cancellationToken).ConfigureAwait(false);
        var nodes = request.Steps!.Where(static step => step.Node is not null).Select(static step => step.Node!).Distinct().ToArray();
        var locators = new Dictionary<string, NodeLocator?>();
        await FindLocatorsAsync().ConfigureAwait(false);
        var probe = await ProbeAsync(app, new ProbeRequest(request.Node ?? nodes.FirstOrDefault(), HasLocator: true), cancellationToken).ConfigureAwait(false);
        var window = await FindWindowAsync(app, probe, cancellationToken).ConfigureAwait(false);
        var before = GetHeldKeys(entry);
        var result = await RecordAsync(
            entry,
            async () =>
            {
                var result = await app.InputAsync(request, cancellationToken).ConfigureAwait(false);

                // Some were not there before the gesture, such as an entry of a menu that it has opened.
                await FindLocatorsAsync().ConfigureAwait(false);
                return result;
            },
            result => TestWriter.WriteSteps(request, locators, window, before, result)).ConfigureAwait(false);
        return WriteInput(result);

        async Task FindLocatorsAsync()
        {
            foreach (var node in nodes)
            {
                if (locators.GetValueOrDefault(node) is null)
                {
                    locators[node] = (await ProbeAsync(app, new ProbeRequest(node, HasLocator: true), cancellationToken).ConfigureAwait(false))?.Locator;
                }
            }
        }
    }

    private static string WriteInput(ActResult result) => Write(result, "Sent.", "It was not sent: the window has closed.");

    private static async Task<NodeLocator?> FindWindowAsync(IInspectedApp app, ProbeResult? probe, CancellationToken cancellationToken)
        => probe is { WindowCount: > 1, Window: { } target } ? (await ProbeAsync(app, new ProbeRequest(target, HasLocator: true), cancellationToken).ConfigureAwait(false))?.Locator : null;

    private Input.KeyModifiers GetHeldKeys(InspectedAppEntry entry)
    {
        lock (_lock)
        {
            return FindLog(entry)?.HeldKeys ?? Input.KeyModifiers.None;
        }
    }

    private static InputStep CreateStep(UIToolArguments step)
    {
        _ = step.GetRequiredText("kind");
        var index = step.GetNumber("index");
        if (index is not (null or >= 0 and <= int.MaxValue) || (index is { } number && number != Math.Floor(number)))
        {
            throw new UIToolException("\"index\" must be a whole number from 0.");
        }

        var (key, modifiers) = KeyNames.Read(step.GetText("key"), step.GetText("modifiers"));
        return new InputStep(
            GetName(step, "kind", s_stepKinds)!,
            step.GetText("node"),
            step.GetNumber("x"),
            step.GetNumber("y"),
            (int?)index,
            step.GetText("button"),
            key,
            modifiers,
            step.GetText("text"),
            step.GetNumber("delta_x") ?? 0,
            step.GetNumber("delta_y") ?? 0,
            step.GetCount("count", 1, InputRequest.MaxCount),
            step.GetNumber("seconds") ?? 0);
    }

    /// <summary>Gets one of some names, in the way in which the app writes it.</summary>
    private static string? GetName(UIToolArguments arguments, string argument, string[] names)
    {
        if (arguments.GetText(argument) is not { } given)
        {
            return null;
        }

        var plain = given.Replace("_", "", StringComparison.Ordinal);
        return names.FirstOrDefault(name => name.Equals(plain, StringComparison.OrdinalIgnoreCase))
            ?? throw new UIToolException($"There is no {argument} \"{given}\". There are {string.Join(", ", names.Select(WriteName))}.");

        // As the schema has it: KeyDown is key_down.
        static string WriteName(string name) => string.Concat(name.Select(static (character, i) => char.IsUpper(character) && i > 0 ? $"_{char.ToLowerInvariant(character)}" : $"{char.ToLowerInvariant(character)}"));
    }
}
