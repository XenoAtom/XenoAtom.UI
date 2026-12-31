// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp.Agents;

namespace XenoAtom.UI.Mcp;

// What a reader does with the pointer and the keyboard, and how the user sees it.
partial class InspectedApp
{
    // The time that all waits of one call can have together.
    private const double MaxWaitSeconds = 10;

    private readonly AgentDesk _desk = AgentDesk.Get(application);

    // Only on the UI thread.
    private (string Name, int Color, double Scale, AgentPicture Picture)? _label;

    /// <summary>What a step needs from the UI thread.</summary>
    private sealed record StepPlan(Window Window, PointF64? Place, RectF64? Node, IReadOnlyList<(InputEvent? Key, TextInputEvent Text)>? Letters, InputEvent Key, AgentPicture? Label, AgentPicture? Keys, bool NeedsClick, bool IsSecret);

    private bool HasPointer => options is { ShowsAgents: true, IsReadOnly: false } && agent is { IsKnown: true, IsPerson: false };

    public Task<AgentInfo> IntroduceAsync(AgentRequest request, CancellationToken cancellationToken = default)
    {
        _desk.Introduce(agent, request.Name, request.IsPerson);
        return Task.FromResult(CreateAgent(agent, agent.Name));
    }

    public Task<AgentList> GetAgentsAsync(CancellationToken cancellationToken = default)
    {
        // It does not need the UI thread, which can hang because of one of them.
        return Task.FromResult(new AgentList(
            [.. _desk.GetAgents().Select(entry => new AgentEntry(CreateAgent(entry.Agent, entry.Name), [.. entry.Acts.Skip(Math.Max(0, entry.Acts.Count - AgentEntry.MaxSteps)).Select(CreateStep)]))],
            agent.Number));

        static AgentStep CreateStep(AgentAct act) => new(act.What, act.Window, act.Node, ToMicroseconds(act.Start), act.End is { } end ? ToMicroseconds(end) : null);

        static long ToMicroseconds(TimeSpan time) => time.Ticks / TimeSpan.TicksPerMicrosecond;
    }

    private AgentInfo CreateAgent(Agent agent, string name)
    {
        var hasColor = agent is { IsKnown: true, IsPerson: false };
        var color = AgentNames.GetColor(agent.Color);
        return new AgentInfo(
            agent.Number, name, hasColor ? color.ToString("X6", CultureInfo.InvariantCulture) : "", hasColor ? AgentNames.GetColorName(agent.Color) : "",
            agent.IsPerson, hasColor && options is { ShowsAgents: true, IsReadOnly: false });
    }

    public Task<ActResult> ActAsync(ActRequest request, CancellationToken cancellationToken = default)
    {
        if (!EnumNames.TryParse<SemanticActions>(request.Action, out var action))
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, $"There is no action \"{request.Action}\". The actions are {string.Join(", ", Enum.GetNames<SemanticActions>().Skip(1))}.");
        }

        var what = action switch
        {
            SemanticActions.SetValue => "fill",
            SemanticActions.ScrollIntoView => "scroll into view",
            SemanticActions.ShowMenu => "show menu",
            _ => action.ToString().ToLowerInvariant(),
        };
        return request.Way switch
        {
            null or ActWay.Direct => ShowAsync(what, request.Node, () => PerformAsync(), cancellationToken),
            ActWay.Pointer => ActByHandAsync(request, action, what, cancellationToken),
            _ => throw new JsonRpcException(InspectedAppErrors.Refused, $"There is no way \"{Cut(request.Way, 100)}\". There are {ActWay.Pointer} and {ActWay.Direct}."),
        };

        async Task<ActResult> PerformAsync()
        {
            var result = await ChangeAsync(
                inspector =>
                {
                    var target = Resolve(inspector, request.Node);
                    var isSecret = SnapshotBuilder.IsSecret(inspector.GetVisual(target)!);
                    return (Perform(inspector, target, action, request.Value), isSecret);
                },
                afterChange: null,
                cancellationToken).ConfigureAwait(false);
            return result with { Way = ActWay.Direct };
        }
    }

    /// <summary>Does an action as a person does it, when the pointer reaches the node. Otherwise the control does it.</summary>
    private async Task<ActResult> ActByHandAsync(ActRequest request, SemanticActions action, string what, CancellationToken cancellationToken)
    {
        VerifyIsNotReadOnly();
        var turn = await TakePointerAsync(cancellationToken).ConfigureAwait(false);
        string? reason = null;
        string? note = null;
        JsonRpcException? failure = null;
        try
        {
            var target = default(NodeRef);
            Window? window = null;
            var result = await ChangeAsync(
                inspector =>
                {
                    target = Resolve(inspector, request.Node);
                    var visual = inspector.GetVisual(target)!;
                    VerifyAction(visual, target, action, request.Value);
                    window = visual.SystemWindow!;
                    Prepare(turn, window, request.Pace, pointer: null);
                    return (true, SnapshotBuilder.IsSecret(visual));
                },
                () => RunAsync(turn, ReachAsync, cancellationToken),
                cancellationToken).ConfigureAwait(false);
            if (failure is not null)
            {
                throw failure;
            }

            return result with { Way = reason is null ? ActWay.Pointer : ActWay.Direct, Note = JoinNotes(JoinNotes(result.Note, reason), note) };

            async Task<bool> ReachAsync()
            {
                var act = _desk.BeginAct(agent, what, target.ToString(), await NameWindowAsync(window!, cancellationToken).ConfigureAwait(false));
                try
                {
                    (var place, reason) = await CallAsync(inspector => FindReach(inspector, target, action, request.Value), cancellationToken).ConfigureAwait(false);
                    if (reason is null && place is null)
                    {
                        // Scroll it into view as a person does, and look again.
                        await CallAsync(inspector => { inspector.GetVisual(target)?.ScrollIntoView(); return true; }, cancellationToken).ConfigureAwait(false);
                        await FinishTurnAsync(window!, cancellationToken).ConfigureAwait(false);
                        (place, reason) = await CallAsync(inspector => FindReach(inspector, target, action, request.Value), cancellationToken).ConfigureAwait(false);
                        reason ??= place is null ? "The control did it itself, because something else is over the node, or it is outside of what can be seen." : null;
                    }

                    if (place is { } at)
                    {
                        // The app hears of the pointer on its way, and can show something else there when it has arrived.
                        if (!await PlayAsync(turn, new InputStep(InputStepKind.Move, X: at.X, Y: at.Y), window!, target, cancellationToken).ConfigureAwait(false))
                        {
                            return false;
                        }

                        await turn.RestAsync(cancellationToken).ConfigureAwait(false);
                        if (await CallAsync(inspector => inspector.GetVisual(target) is { } visual && ReferenceEquals(visual.SystemWindow, window) && Reaches(inspector, window!, visual, at), cancellationToken).ConfigureAwait(false))
                        {
                            await turn.PressAsync(PointerButton.Left, cancellationToken, hasRested: true).ConfigureAwait(false);
                            await turn.ReleaseAsync(PointerButton.Left, cancellationToken).ConfigureAwait(false);
                            if (window!.View is null)
                            {
                                return true;
                            }

                            await FinishTurnAsync(window, cancellationToken).ConfigureAwait(false);
                            reason = action == SemanticActions.SetValue ? await FillAsync().ConfigureAwait(false) : null;
                        }
                        else
                        {
                            reason = "The control did it itself, because the app has changed while the pointer went there.";
                        }
                    }

                    if (reason is null)
                    {
                        return true;
                    }

                    await PointAsync(turn, target.ToString(), cancellationToken).ConfigureAwait(false);
                    try
                    {
                        return await CallAsync(inspector => Perform(inspector, Resolve(inspector, request.Node), action, request.Value), cancellationToken).ConfigureAwait(false);
                    }
                    catch (JsonRpcException exception)
                    {
                        // The control has not done it. After a click, an exception would only say that nobody knows what has changed.
                        failure = exception;
                        return false;
                    }
                }
                finally
                {
                    _desk.EndAct(agent, act);
                }
            }

            // Writes the text over the old one, and says why this did not work. Each letter goes to where the keyboard is, so this has to be the field until the end.
            async Task<string?> FillAsync()
            {
                const string lost = "The control did it itself, because the keyboard went somewhere else.";
                if (!await HasKeyboardAsync().ConfigureAwait(false))
                {
                    return lost;
                }

                var command = application.KeyboardStyle == KeyboardStyle.Mac ? KeyModifiers.System : KeyModifiers.Control;
                _ = await PlayAsync(turn, new InputStep(InputStepKind.Key, Key: nameof(Key.A), Modifiers: command.ToString()), window!, target, cancellationToken).ConfigureAwait(false);
                if (!await CallAsync(inspector => inspector.GetVisual(target) is TextField { IsFocused: true, Editor: var editor } && editor.Selection.Start == 0 && editor.Selection.End == editor.Text.Length, cancellationToken).ConfigureAwait(false))
                {
                    return "The control did it itself, because the shortcut that selects all does something else here.";
                }

                var write = string.IsNullOrEmpty(request.Value) ? new InputStep(InputStepKind.Key, Key: nameof(Key.Delete)) : new InputStep(InputStepKind.Text, Text: request.Value);
                _ = await PlayAsync(turn, write, window!, target, cancellationToken, writer: target.Number).ConfigureAwait(false);

                // The value counts at once, as when the control does it.
                var isSame = await CallAsync(
                    inspector =>
                    {
                        if (inspector.GetVisual(target) is not TextField field)
                        {
                            return true;
                        }

                        field.CommitEdit();
                        return field.Editor.Text.ToString() == (request.Value ?? "");
                    },
                    cancellationToken).ConfigureAwait(false);
                if (!isSame && !await HasKeyboardAsync().ConfigureAwait(false))
                {
                    return lost;
                }

                note = isSame ? null : "The field has another text now than the one that was written: the app changes or limits it.";
                return null;
            }

            Task<bool> HasKeyboardAsync() => CallAsync(inspector => inspector.GetVisual(target) is { IsFocused: true, SystemWindow: { } own } && ReferenceEquals(own, window), cancellationToken);
        }
        catch (AgentBrokenException exception)
        {
            throw new JsonRpcException(InspectedAppErrors.Unknown, exception.Message);
        }
        finally
        {
            await FinishAsync(turn, staysOpen: false).ConfigureAwait(false);
        }
    }

    public async Task<ActResult> InputAsync(InputRequest request, CancellationToken cancellationToken = default)
    {
        VerifyIsNotReadOnly();
        if (request.Kind == InputKind.Files)
        {
            return await GiveFilesAsync(request, cancellationToken).ConfigureAwait(false);
        }

        var steps = CreateSteps(request);
        var what = request.Kind == InputKind.Wheel ? "scroll" : request.Kind == InputKind.Steps ? "gesture" : request.Kind.ToLowerInvariant();
        var interruption = agent.TakeInterruption();
        if (interruption is not null && steps[0].Kind is InputStepKind.Release or InputStepKind.KeyUp or InputStepKind.Move)
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, interruption);
        }

        var turn = await TakePointerAsync(cancellationToken).ConfigureAwait(false);
        var isComplete = false;
        string? note = null;
        int? stepsDone = null;
        turn.IsAboutSecret = false;
        try
        {
            Window? window = null;
            var result = await ChangeAsync(
                inspector =>
                {
                    window = request.Node is null && turn.Window is { View: not null } last ? last : FindWindow(inspector, request.Node ?? steps.Find(static step => step.Node is not null)?.Node);
                    Prepare(turn, window, request.Pace, request.Pointer);

                    // What is wrong with the first step is an error, because nothing was done.
                    var first = Plan(inspector, turn, steps[0], window, default);
                    return (true, first.Window.FocusedVisual is { } focused && SnapshotBuilder.IsSecret(focused));
                },
                () => RunAsync(turn, PlayAllAsync, cancellationToken),
                cancellationToken).ConfigureAwait(false);
            isComplete = note is null;
            var held = isComplete ? turn.DescribeAll() : null;
            if (held is not null)
            {
                note = string.Create(CultureInfo.InvariantCulture, $"Still down: {held}. The next call goes on with it. Without one in {_desk.MaxOpenTime.TotalSeconds} seconds the gesture is canceled.");
            }

            return result with { Way = ActWay.Pointer, Held = held, Note = JoinNotes(interruption, note), IsSecret = result.IsSecret || turn.IsAboutSecret, StepsDone = stepsDone };

            async Task<bool> PlayAllAsync()
            {
                var act = _desk.BeginAct(agent, what, request.Node ?? steps[0].Node, await NameWindowAsync(window!, cancellationToken).ConfigureAwait(false));
                try
                {
                    for (var i = 0; i < steps.Count; i++)
                    {
                        try
                        {
                            if (!await PlayAsync(turn, steps[i], window!, default, cancellationToken).ConfigureAwait(false))
                            {
                                // The first event has found no window, or one of them has closed it, which is fine.
                                stepsDone = i;
                                note = i > 0 && i < steps.Count - 1 ? $"The window has closed after step {i} of {steps.Count}." : null;
                                return i > 0;
                            }
                        }
                        catch (Exception exception) when ((i > 0 && exception is AgentBrokenException) || exception is JsonRpcException { Code: InspectedAppErrors.Refused or InspectedAppErrors.NotFound or InspectedAppErrors.NotVisible })
                        {
                            stepsDone = i;
                            note = $"Step {i + 1} of {steps.Count} was not done, and what was down was let go. {exception.Message}";

                            // Now, so that the answer has what this changes.
                            await LetGoAsync(turn).ConfigureAwait(false);
                            return true;
                        }
                    }

                    return true;
                }
                finally
                {
                    _desk.EndAct(agent, act);
                }
            }
        }
        catch (AgentBrokenException exception)
        {
            throw new JsonRpcException(InspectedAppErrors.Unknown, exception.Message);
        }
        finally
        {
            await FinishAsync(turn, isComplete).ConfigureAwait(false);
        }
    }

    private static string? JoinNotes(string? one, string? other) => one is null ? other : other is null ? one : $"{one} {other}";

    private void VerifyIsNotReadOnly()
    {
        if (options.IsReadOnly)
        {
            throw new JsonRpcException(InspectedAppErrors.ReadOnly, "This app only lets you look. It has started its endpoint with IsReadOnly.");
        }
    }

    /// <summary>Waits until nobody else uses the pointer.</summary>
    private async Task<AgentTurn> TakePointerAsync(CancellationToken cancellationToken)
    {
        var (turn, refusal) = await _desk.BeginAsync(agent, _desk.Patience, cancellationToken).ConfigureAwait(false);
        if (turn is null)
        {
            throw new JsonRpcException(InspectedAppErrors.Refused, refusal!);
        }

        turn.Patience = options.Patience;
        return turn;
    }

    /// <summary>Lets go of what is down, unless the next call goes on with it.</summary>
    private async Task FinishAsync(AgentTurn turn, bool staysOpen)
    {
        if (staysOpen && turn.IsHolding)
        {
            turn.StayOpen();
            return;
        }

        await LetGoAsync(turn).ConfigureAwait(false);
        turn.End();
    }

    private static async Task LetGoAsync(AgentTurn turn)
    {
        if (turn.IsHolding)
        {
            await turn.LetGoAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Runs the steps, and then waits for the turn that handles the last input.</summary>
    private async Task<bool> RunAsync(AgentTurn turn, Func<Task<bool>> play, CancellationToken cancellationToken)
    {
        var isDone = await play().ConfigureAwait(false);
        turn.StepModifiers = KeyModifiers.None;
        await CallAsync(static _ => true, cancellationToken).ConfigureAwait(false);
        return isDone;
    }

    /// <summary>Decides how fast it goes, on the UI thread.</summary>
    private void Prepare(AgentTurn turn, Window window, string? pace, string? pointer)
    {
        var isDown = turn.Buttons != PointerButtons.None;
        var kind = Parse(pointer, isDown ? turn.PointerKind : PointerKind.Mouse);
        if (isDown && kind != turn.PointerKind)
        {
            throw Refuse($"The {turn.PointerKind.ToString().ToLowerInvariant()} holds a button down, so nothing else can go on with the gesture. It is canceled now.");
        }

        turn.Window = window;
        turn.IsSeen = HasPointer;
        turn.PointerKind = kind;

        // The clock of a test stands still while nobody moves it.
        var hasTime = ReferenceEquals(application.TimeProvider, TimeProvider.System) || application.TimeProvider is IPlayedClock;
        var isWindowSeen = (window.State & (WindowState.Hidden | WindowState.Covered)) == 0;
        turn.HasMotion = !application.PeekReducedMotion;
        turn.Begin(!isWindowSeen || !turn.HasMotion ? AgentPace.Now
            : pace is not null ? Parse(pace, AgentPace.Now)
            : turn.IsSeen && hasTime ? AgentPace.Person : AgentPace.Now);
    }

    private Task<string> NameWindowAsync(Window window, CancellationToken cancellationToken) => CallAsync(inspector => inspector.GetNode(window).ToString(), cancellationToken);

    /// <summary>Does something that needs no pointer. Before it, the pointer of the reader goes to the node, so that the user sees what is meant. The application does not hear of this.</summary>
    private async Task<ActResult> ShowAsync(string what, string node, Func<Task<ActResult>> act, CancellationToken cancellationToken)
    {
        if (!HasPointer)
        {
            return await act().ConfigureAwait(false);
        }

        // It needs no pointer, but it can move the keyboard away from what another agent writes now.
        await _desk.WaitForOthersAsync(agent, _desk.Patience, cancellationToken).ConfigureAwait(false);
        var (turn, _) = await _desk.BeginAsync(agent, TimeSpan.Zero, cancellationToken).ConfigureAwait(false);
        if (turn is null || turn.IsHolding)
        {
            // Somebody else has the pointer. This needs none.
            turn?.StayOpen();
            return await act().ConfigureAwait(false);
        }

        AgentAct? written = null;
        try
        {
            turn.Patience = options.Patience;
            var (window, name) = await CallAsync(
                inspector =>
                {
                    if (inspector.GetVisual(Resolve(inspector, node))?.SystemWindow is not { } window)
                    {
                        return default;
                    }

                    Prepare(turn, window, pace: null, pointer: null);
                    return (window, inspector.GetNode(window).ToString());
                },
                cancellationToken).ConfigureAwait(false);
            if (window is not null)
            {
                written = _desk.BeginAct(agent, what, node, name);
                await PointAsync(turn, node, cancellationToken).ConfigureAwait(false);
            }

            return await act().ConfigureAwait(false);
        }
        catch (AgentBrokenException)
        {
            // The user has clicked meanwhile. The act has nothing to do with the pointer.
            return await act().ConfigureAwait(false);
        }
        finally
        {
            if (written is not null)
            {
                _desk.EndAct(agent, written);
            }

            await FinishAsync(turn, staysOpen: false).ConfigureAwait(false);
        }
    }

    /// <summary>Brings the drawn pointer to a node, without input.</summary>
    private async Task PointAsync(AgentTurn turn, string node, CancellationToken cancellationToken)
    {
        if (!turn.IsSeen)
        {
            return;
        }

        var (window, shown, label) = await CallAsync(
            inspector =>
            {
                var visual = inspector.GetVisual(Resolve(inspector, node))!;
                return (visual.SystemWindow!, GetShown(visual, visual.SystemWindow!), CreateLabel(visual.SystemWindow!));
            },
            cancellationToken).ConfigureAwait(false);
        if (shown is { } bounds)
        {
            turn.Show(label, keys: null);
            await turn.MoveAsync(window, bounds.Center, bounds, sends: false, isForKeyboard: false, isMove: false, static () => Task.CompletedTask, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Makes steps of a request, and finds what is wrong with it.</summary>
    private static List<InputStep> CreateSteps(InputRequest request)
    {
        VerifyCount(request.Count);
        var pointer = new InputStep(InputStepKind.Move, X: request.X, Y: request.Y, Modifiers: request.Modifiers, Button: request.Button);
        if (request is { X: null, Y: null })
        {
            pointer = pointer with { Node = request.Node };
        }

        switch (request.Kind)
        {
            case InputKind.Text:
                return [new InputStep(InputStepKind.Text, request.Node, Text: VerifyText(request.Text))];
            case InputKind.Key:
                return [new InputStep(InputStepKind.Key, request.Node, Key: request.Key ?? throw Refuse("The key is missing."), Modifiers: request.Modifiers, Count: request.Count)];
            case InputKind.Hover:
                return [pointer];
            case InputKind.Click:
                return [pointer with { Kind = InputStepKind.Click, Count = request.Count }];
            case InputKind.Wheel:
                return [pointer with { Kind = InputStepKind.Wheel, DeltaX = request.DeltaX, DeltaY = request.DeltaY, Count = request.Count }];
            case InputKind.Drag:
                if (request is not { ToX: { } toX, ToY: { } toY })
                {
                    throw Refuse("A drag needs the place where it ends.");
                }

                VerifyNumber(toX);
                VerifyNumber(toY);
                return [pointer with { Kind = InputStepKind.Press }, new InputStep(InputStepKind.Release, X: toX, Y: toY, Modifiers: request.Modifiers, Button: request.Button)];
            case InputKind.Steps:
                if (request.Steps is not { Count: > 0 and <= InputRequest.MaxSteps } steps)
                {
                    throw Refuse($"A gesture has from 1 to {InputRequest.MaxSteps} steps.");
                }

                return steps.Sum(static step => step.Seconds) <= MaxWaitSeconds
                    ? [.. steps]
                    : throw Refuse($"All waits of a call have at most {MaxWaitSeconds} seconds together. A button that is down stays down until the next call.");
            default:
                throw Refuse($"There is no kind {request.Kind} of input.");
        }
    }

    private static JsonRpcException Refuse(string message) => new(InspectedAppErrors.Refused, message);

    private static void VerifyCount(int count)
    {
        if (count is < 1 or > InputRequest.MaxCount)
        {
            throw Refuse($"The count is from 1 to {InputRequest.MaxCount}.");
        }
    }

    /// <summary>Does one step.</summary>
    /// <param name="turn">The turn.</param>
    /// <param name="step">The step.</param>
    /// <param name="window">The window of a place without a node.</param>
    /// <param name="target">The node of an action, or none.</param>
    /// <param name="cancellationToken">Ends it.</param>
    /// <param name="writer">The number of the only visual that may get the text, or 0.</param>
    /// <returns>Whether the window was there.</returns>
    private async Task<bool> PlayAsync(AgentTurn turn, InputStep step, Window window, NodeRef target, CancellationToken cancellationToken, int writer = 0)
    {
        var plan = await CallAsync(inspector => Plan(inspector, turn, step, window, target), cancellationToken).ConfigureAwait(false);
        if (plan.Window.View is null)
        {
            return false;
        }

        turn.Window = plan.Window;
        if (plan.NeedsClick)
        {
            // A person clicks into a field before writing. The caret stays where it was.
            await PlayAsync(turn, new InputStep(InputStepKind.Click, X: plan.Place!.Value.X, Y: plan.Place.Value.Y), plan.Window, target, cancellationToken).ConfigureAwait(false);
            await FinishTurnAsync(plan.Window, cancellationToken).ConfigureAwait(false);
            plan = await CallAsync(inspector => Plan(inspector, turn, step, window, target), cancellationToken).ConfigureAwait(false);
            if (plan.NeedsClick)
            {
                throw Refuse("The field did not get the keyboard after a click on it, so nothing was written.");
            }
        }

        turn.StepModifiers = Parse(step.Modifiers, KeyModifiers.None);
        turn.Show(plan.Label, plan.Keys);
        if (plan.Place is { } place)
        {
            var isForKeyboard = plan.Letters is not null || step.Kind is InputStepKind.Key or InputStepKind.KeyDown or InputStepKind.KeyUp;
            if (!isForKeyboard || turn.IsSeen)
            {
                await turn.MoveAsync(plan.Window, place, plan.Node, sends: !isForKeyboard, isForKeyboard, step.Kind == InputStepKind.Move, () => FinishTurnAsync(plan.Window, cancellationToken), cancellationToken).ConfigureAwait(false);
            }
        }

        var button = Parse(step.Button, PointerButton.Left);
        switch (step.Kind)
        {
            case InputStepKind.Press:
                await turn.PressAsync(button, cancellationToken).ConfigureAwait(false);
                break;
            case InputStepKind.Release:
                await turn.ReleaseAsync(button, cancellationToken).ConfigureAwait(false);
                break;
            case InputStepKind.Click:
                for (var i = 0; i < step.Count && plan.Window.View is not null; i++)
                {
                    if (i > 0)
                    {
                        // A person is slower than the app, so the second click goes to what the first one has opened.
                        await FinishTurnAsync(plan.Window, cancellationToken).ConfigureAwait(false);
                    }

                    await turn.PressAsync(button, cancellationToken).ConfigureAwait(false);
                    await turn.ReleaseAsync(button, cancellationToken).ConfigureAwait(false);
                }

                break;
            case InputStepKind.Wheel:
                for (var i = 0; i < step.Count; i++)
                {
                    await turn.WheelAsync(new ScrollDelta(step.DeltaX, step.DeltaY) { Source = ScrollSource.Wheel }, cancellationToken).ConfigureAwait(false);
                }

                break;
            case InputStepKind.Key:
                for (var i = 0; i < step.Count && plan.Window.View is not null; i++)
                {
                    await turn.KeyDownAsync(plan.Window, plan.Key, plan.IsSecret, cancellationToken).ConfigureAwait(false);
                    await turn.KeyUpAsync(plan.Window, plan.Key, cancellationToken).ConfigureAwait(false);
                }

                break;
            case InputStepKind.KeyDown:
                await turn.KeyDownAsync(plan.Window, plan.Key, plan.IsSecret, cancellationToken).ConfigureAwait(false);
                break;
            case InputStepKind.KeyUp:
                await turn.KeyUpAsync(plan.Window, plan.Key, cancellationToken).ConfigureAwait(false);
                break;
            case InputStepKind.Text:
                await turn.TextAsync(plan.Window, plan.Letters!, writer, cancellationToken).ConfigureAwait(false);
                break;
            case InputStepKind.Wait:
                await turn.WaitAsync(TimeSpan.FromSeconds(step.Seconds), cancellationToken).ConfigureAwait(false);
                break;
        }

        if (plan.Window.View is not null)
        {
            await FinishTurnAsync(plan.Window, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>Gets the part of a visual that the window can show, or <see langword="null"/> when there is none.</summary>
    private static RectF64? GetShown(Visual visual, Window window)
    {
        var bounds = SnapshotBuilder.GetBounds(visual);
        var inside = RectF64.Intersect(bounds, RectF64.FromSize(0, 0, window.Size.Width, window.Size.Height));
        return !inside.IsEmpty ? inside : !bounds.IsEmpty && IsInWindow(window, bounds.Center) ? bounds : null;
    }

    /// <summary>Finds the place, the keys and the pictures of a step, on the UI thread. What is wrong with the step is said here.</summary>
    /// <param name="inspector">The inspector.</param>
    /// <param name="turn">The turn.</param>
    /// <param name="step">The step.</param>
    /// <param name="window">The window of a place without a node.</param>
    /// <param name="target">The node of an action, whose step has only a place.</param>
    private StepPlan Plan(AppInspector inspector, AgentTurn turn, InputStep step, Window window, NodeRef target)
    {
        VerifyCount(step.Count);
        var visual = step.Node is null ? null : inspector.GetVisual(Resolve(inspector, step.Node))!;
        window = visual?.SystemWindow ?? window;
        var isForKeyboard = step.Kind is InputStepKind.Text or InputStepKind.Key or InputStepKind.KeyDown or InputStepKind.KeyUp;

        // Before anything can fail: also what was only meant for a secret is written down nowhere.
        turn.IsAboutSecret |= isForKeyboard && ((visual is not null && SnapshotBuilder.IsSecret(visual)) || HasSecretKeyboard(window));
        var place = default(PointF64?);
        IReadOnlyList<(InputEvent? Key, TextInputEvent Text)>? letters = null;
        var key = default(InputEvent);
        var needsClick = false;
        string? shortcut = null;
        switch (step.Kind)
        {
            case InputStepKind.Text:
                var text = VerifyText(step.Text);
                if (visual is TextField { IsFocused: false } field && field.Editor.Selection is { IsEmpty: true } selection
                    && FindCaretPlace(field, selection.Caret.Index) is { } caret && Reaches(inspector, window, field, caret))
                {
                    (needsClick, place) = (true, caret);
                }
                else
                {
                    FocusFirst(inspector, window, step.Node);
                    if (window.IsBlocked || window.FocusedVisual is not { IsEffectivelyEnabled: true } focused || focused.GetTextInput() is null)
                    {
                        throw Refuse("No node that takes text has the keyboard. Give the node of a field.");
                    }
                }

                letters = CreateLetters(text);
                break;
            case InputStepKind.Key or InputStepKind.KeyDown or InputStepKind.KeyUp:
                key = ParseKey(step.Key ?? throw Refuse("The key is missing.")) with { Modifiers = Parse(step.Modifiers, KeyModifiers.None) };
                FocusFirst(inspector, window, step.Node);
                shortcut = GetShortcut(window, key, turn.Modifiers);
                break;
            case InputStepKind.Wait:
                if (step.Seconds is not (> 0 and <= InputStep.MaxSeconds))
                {
                    throw Refuse($"A wait has more than 0 and at most {InputStep.MaxSeconds} seconds.");
                }

                break;
            case InputStepKind.Move or InputStepKind.Press or InputStepKind.Release or InputStepKind.Click or InputStepKind.Wheel:
                VerifyNumber(step.DeltaX);
                VerifyNumber(step.DeltaY);
                if (Parse(step.Button, PointerButton.Left) == PointerButton.None)
                {
                    throw Refuse("A click needs a button.");
                }

                place = GetPlace(window, visual, step);
                if (place is null && step.Kind == InputStepKind.Move)
                {
                    throw Refuse("Give a node, or both x and y.");
                }

                if (place is null && turn.Buttons == PointerButtons.None && step.Kind is InputStepKind.Click or InputStepKind.Press or InputStepKind.Wheel)
                {
                    // Where this agent has left it. The mouse of the user can have moved the pointer meanwhile, so it goes there again.
                    if (agent.LastPlace is not ({ View: not null } last, var there) || !IsInWindow(last, there))
                    {
                        throw Refuse("Give a node, or both x and y.");
                    }

                    (window, place) = (last, there);
                }

                if (step.Kind == InputStepKind.Release && (turn.Buttons & AgentTurn.GetFlag(Parse(step.Button, PointerButton.Left))) == 0)
                {
                    throw Refuse("This button is not down.");
                }

                break;
            default:
                throw Refuse($"There is no step \"{Cut(step.Kind, 100)}\".");
        }

        RectF64? shown = null;
        if (turn.IsSeen)
        {
            var used = visual ?? (target.IsNone ? null : inspector.GetVisual(target)) ?? (isForKeyboard ? window.FocusedVisual : place is { } at ? FindTarget(window, at) : null);
            shown = used is null or Window ? null : GetShown(used, window);
            if (place is null && isForKeyboard && shown is { } bounds && !turn.IsHolding)
            {
                // The pointer rests beside the caret or in the node, so that the user sees where the keys go. It is there already after a click.
                place = agent.LastPlace is ({ } last, var there) && ReferenceEquals(last, window) && bounds.Contains(there) ? there : bounds.Center;
            }
        }

        var keys = shortcut is null || !HasPointer ? null : AgentPainter.CreateLabel(application.Texts, shortcut, agent.Color, (window.Scope?.Theme ?? Theme.Nocturne).Sizes.TextScale);
        return new StepPlan(window, place, shown, letters, key, CreateLabel(window), keys, needsClick, isForKeyboard && HasSecretKeyboard(window));

        static bool HasSecretKeyboard(Window window) => window.FocusedVisual is { } focused && SnapshotBuilder.IsSecret(focused);
    }

    /// <summary>Makes the name beside the pointer, on the UI thread, which has the fonts.</summary>
    private AgentPicture? CreateLabel(Window window)
    {
        if (!HasPointer)
        {
            return null;
        }

        var (name, color, scale) = (agent.ShortName, agent.Color, (window.Scope?.Theme ?? Theme.Nocturne).Sizes.TextScale);
        if (_label is not { } label || label.Name != name || label.Color != color || label.Scale != scale)
        {
            _label = label = (name, color, scale, AgentPainter.CreateLabel(application.Texts, name, color, scale));
        }

        return label.Picture;
    }

    /// <summary>Finds the node that a step with only a place uses: the visual there with which somebody can do something.</summary>
    private static Visual? FindTarget(Window window, PointF64 place)
    {
        for (var visual = SnapshotBuilder.FindVisual(window, place); visual is not null and not Window; visual = visual.Parent)
        {
            if (HasActions(visual))
            {
                return visual;
            }
        }

        return null;
    }

    // Most visuals can be scrolled into view, and have a menu when something around them has one. That is nothing to click on.
    private static bool HasActions(Visual visual) => (SnapshotBuilder.Describe(visual).Actions & ~(SemanticActions.ScrollIntoView | SemanticActions.ShowMenu | SemanticActions.Focus)) != 0;

    /// <summary>Gets whether a click at a place goes to a visual, and not to something over it or a control in it.</summary>
    private static bool Reaches(AppInspector inspector, Window window, Visual visual, PointF64 place)
    {
        if (window.IsBlocked || !visual.IsEffectivelyEnabled || !IsInWindow(window, place) || IsBehindMenu())
        {
            return false;
        }

        for (var part = visual; part is not null; part = part.Parent)
        {
            if (!part.IsHitTestVisible)
            {
                // The click would go through it.
                return false;
            }
        }

        for (var found = SnapshotBuilder.FindVisual(window, place); found is not null; found = found.Parent)
        {
            if (ReferenceEquals(found, visual))
            {
                return true;
            }

            if (HasActions(found))
            {
                return false;
            }
        }

        return false;

        // An open menu takes the first click outside of it, and only closes.
        bool IsBehindMenu()
        {
            for (var i = window.Layers.Count - 1; i >= 0; i--)
            {
                var layer = window.Layers[i];
                if (layer.IsSelfOrAround(visual))
                {
                    return false;
                }

                if (layer is { IsPointerTarget: true, PassesPress: false })
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Finds where a click does the same as an action.</summary>
    /// <returns>The place, or the reason why the control has to do it. Without both, the node can come into view.</returns>
    private (PointF64? Place, string? Reason) FindReach(AppInspector inspector, NodeRef target, SemanticActions action, string? value)
    {
        if (inspector.GetVisual(target) is not { SystemWindow: { } window } visual)
        {
            return (null, "The node has gone.");
        }

        var actions = SnapshotBuilder.Describe(visual).Actions;
        if (!visual.IsEffectivelyEnabled || window.IsBlocked)
        {
            return (null, "The node cannot be used now.");
        }

        if (action == SemanticActions.SetValue)
        {
            if (visual is not TextField field)
            {
                return (null, "The control did it itself, because it is no field for text.");
            }

            if (value is null || value.Length > InputRequest.MaxTextLength || value.Any(char.IsControl))
            {
                return (null, $"The control did it itself, because the text has more than {InputRequest.MaxTextLength} characters, or several lines.");
            }

            return (FindCaretPlace(field, int.MaxValue) is { } end && Reaches(inspector, window, field, end) ? end : FindIn(visual), null);
        }

        // With several of them, a click does the first one, and nobody knows which one that is.
        const SemanticActions clicks = SemanticActions.Press | SemanticActions.Toggle | SemanticActions.Select;
        if ((actions & clicks) != action)
        {
            return (null, (clicks & action) == 0 ? "The control did it itself, because no click does this." : "The control did it itself, because a click on it can do something else.");
        }

        return (FindIn(visual), null);

        PointF64? FindIn(Visual visual)
        {
            var bounds = SnapshotBuilder.GetBounds(visual);
            ReadOnlySpan<(double X, double Y)> places = [(.5, .5), (.25, .5), (.75, .5), (.1, .5), (.9, .5), (.5, .2), (.5, .8)];
            foreach (var (x, y) in places)
            {
                var place = new PointF64(bounds.Left + (bounds.Width * x), bounds.Top + (bounds.Height * y));
                if (Reaches(inspector, window, visual, place))
                {
                    return place;
                }
            }

            return null;
        }
    }

    /// <summary>Gets the place before a character of a text in the window, or <see langword="null"/> when nobody can see it or the visual has no text.</summary>
    internal static PointF64? FindCaretPlace(Visual visual, int index)
    {
        PointF64 place;
        Visual host;
        if (visual is TextField field)
        {
            host = field.View;
            place = field.View.GetCaretPlace(index);
        }
        else if (visual is ISelectableText { Shown: { } lines } text)
        {
            host = text.Host;
            var caret = lines.GetCaret(Math.Clamp(index, 0, lines.Text.Length));
            place = new PointF64(text.Place.Left + text.GetLeft(lines) + caret.Left, text.Place.Top + ((caret.Top + caret.Bottom) / 2));
        }
        else
        {
            return null;
        }

        var bounds = SnapshotBuilder.GetBounds(host);
        var origin = host.GetPositionInWindow();
        return new PointF64(Math.Clamp(origin.X + place.X, bounds.Left + 1, Math.Max(bounds.Left + 1, bounds.Right - 1)), Math.Clamp(origin.Y + place.Y, bounds.Top + 1, Math.Max(bounds.Top + 1, bounds.Bottom - 1)));
    }

    /// <summary>Gets the place of a step in its window, or <see langword="null"/> when it has none.</summary>
    private static PointF64? GetPlace(Window window, Visual? visual, InputStep step)
    {
        if (step.X is null != step.Y is null || (step.Index is not null && (step.X is not null || visual is null)))
        {
            throw Refuse("Give a node, a node with x and y or with index, or both x and y.");
        }

        VerifyNumber(step.X ?? 0);
        VerifyNumber(step.Y ?? 0);
        PointF64 place;
        if (visual is null)
        {
            if (step is not { X: { } x, Y: { } y })
            {
                return null;
            }

            place = new PointF64(x, y);
        }
        else if (step.Index is { } index)
        {
            place = FindCaretPlace(visual, Math.Max(0, index)) ?? throw Refuse("The node has no text with places. Give x and y instead of index.");
        }
        else
        {
            var bounds = SnapshotBuilder.GetBounds(visual);
            place = step is { X: { } x, Y: { } y } ? new PointF64(bounds.Left + x, bounds.Top + y) : bounds.Center;
        }

        var size = window.Size;
        return IsInWindow(window, place)
            ? place
            : throw Refuse(string.Create(CultureInfo.InvariantCulture, $"The place ({place.X:0.##}, {place.Y:0.##}) is outside of the window, which has {size.Width:0.##} × {size.Height:0.##}. Scroll the node into view first."));
    }

    /// <summary>Gets whether a place is in a window, or in one of its popups that has a window of its own and can go over the edge.</summary>
    private static bool IsInWindow(Window window, PointF64 place)
    {
        if (place.X >= 0 && place.Y >= 0 && place.X < window.Size.Width && place.Y < window.Size.Height)
        {
            return true;
        }

        foreach (var layer in window.Layers)
        {
            if (layer is { HasWindow: true, WindowPlace: { } popup } && popup.Contains(place))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Makes what the window gets for a text: for each letter the key, the text and the key again. A sign that no key has comes alone, as from an input method.</summary>
    private static List<(InputEvent? Key, TextInputEvent Text)> CreateLetters(string text)
    {
        var letters = new List<(InputEvent?, TextInputEvent)>();
        var characters = StringInfo.GetTextElementEnumerator(text);
        while (characters.MoveNext())
        {
            var character = characters.GetTextElement();
            var (letter, shift) = TypedKey.Find(character);
            letters.Add((letter == Key.None ? null : new InputEvent { Key = letter, Modifiers = shift }, new TextInputEvent { Kind = TextInputEventKind.Commit, Text = character, Caret = character.Length }));
        }

        return letters;
    }

    private static InputEvent ParseKey(string key) => key.Trim().ToUpperInvariant() switch
    {
        "SHIFT" => new InputEvent { PhysicalKey = PhysicalKey.ShiftLeft },
        "CONTROL" => new InputEvent { PhysicalKey = PhysicalKey.ControlLeft },
        "ALT" => new InputEvent { PhysicalKey = PhysicalKey.AltLeft },
        "SYSTEM" => new InputEvent { PhysicalKey = PhysicalKey.SystemLeft },
        "ALTGR" => new InputEvent { PhysicalKey = PhysicalKey.AltRight },
        _ => new InputEvent { Key = Parse<Key>(key, default) },
    };

    /// <summary>Gets the words for a shortcut, or <see langword="null"/> for another key: what it does is seen in the app. What goes to a secret is never shown.</summary>
    private string? GetShortcut(Window window, in InputEvent key, KeyModifiers held)
    {
        var isMac = application.KeyboardStyle == KeyboardStyle.Mac;
        var modifiers = key.Modifiers | held;
        if (key.Key == Key.None || (modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.System)) == 0 || (window.FocusedVisual is { } focused && SnapshotBuilder.IsSecret(focused)))
        {
            return null;
        }

        var words = new StringBuilder();
        Add(KeyModifiers.Control, "Ctrl");
        Add(KeyModifiers.Alt, isMac ? "Option" : "Alt");
        Add(KeyModifiers.Shift, "Shift");
        Add(KeyModifiers.System, isMac ? "Cmd" : "Win");

        // The digits are D0 to D9.
        var name = key.Key.ToString();
        return words.Append(name is ['D', >= '0' and <= '9'] ? name[1..] : name).ToString();

        void Add(KeyModifiers modifier, string name)
        {
            if ((modifiers & modifier) != 0)
            {
                words.Append(name).Append('+');
            }
        }
    }
}
