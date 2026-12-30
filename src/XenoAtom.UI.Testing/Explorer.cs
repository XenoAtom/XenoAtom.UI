// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Testing;

/// <summary>Uses an application as a person does who tries everything, and looks after it for what is wrong in each application.</summary>
internal sealed class Explorer(TestApplication app)
{
    // An update that was forgotten shows only in the picture then, and this costs more than all the rest.
    private const int StepsPerCheck = 8;

    // A test that has failed can take longer, but not without an end.
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(20);

    private static readonly Key[] s_keys =
    [
        Key.Tab, Key.Tab, Key.Tab, Key.Enter, Key.Space, Key.Escape, Key.Left, Key.Right, Key.Up, Key.Down, Key.Home, Key.End, Key.PageUp, Key.PageDown, Key.Backspace, Key.Delete,
        Key.F10, Key.A, Key.C, Key.S, Key.V, Key.X, Key.Z,
    ];

    private static readonly KeyModifiers[] s_modifiers = [KeyModifiers.None, KeyModifiers.None, KeyModifiers.None, KeyModifiers.Shift, KeyModifiers.Control, KeyModifiers.Control | KeyModifiers.Shift];

    private static readonly string[] s_texts = ["a", "", "12", "-1.5", "Zoë 語 🎹", new string('w', 200), "a\nb"];

    private static readonly SemanticActions[] s_actions = [.. Enum.GetValues<SemanticActions>().Where(static action => action != SemanticActions.None)];

    /// <summary>Plays random actions, and fails with the shortest list that still shows the failure.</summary>
    public static void Run(Func<Window> create, TestOptions options, int seed, int count)
    {
        var actions = RandomAction.Create(new Random(seed), count);
        if (Play(create, options, actions, StepsPerCheck) is not { } failure)
        {
            return;
        }

        var start = Stopwatch.GetTimestamp();
        actions = actions[..failure.Steps.Count];
        var isRepeated = Play(create, options, actions, int.MaxValue) is not null;
        if (isRepeated)
        {
            actions = RandomAction.Shorten(actions, fewer => Stopwatch.GetElapsedTime(start) < s_patience && Play(create, options, fewer, int.MaxValue) is not null);

            // The last time with all that a record can have.
            failure = Play(create, options with { RecordsChanges = options.RecordFolder is not null }, actions, int.MaxValue) ?? failure;
        }

        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"The application fails after {failure.Steps.Count} actions of the seed {seed}: {failure.Exception.Message}");
        if (!isRepeated)
        {
            text.Append("\nA new application does not fail after the same actions, so the list is not made shorter. Does the function that creates the window use something from the run before, or another thread?");
        }

        for (var i = 0; i < failure.Steps.Count; i++)
        {
            text.Append(CultureInfo.InvariantCulture, $"\n  {i + 1}. {failure.Steps[i]}");
        }

        if (failure.Record is { } record)
        {
            text.Append("\nThe record: ").Append(record);
        }

        throw new TestFailedException(text.ToString(), failure.Exception);
    }

    /// <summary>Plays actions in a new application.</summary>
    /// <returns>What has failed, or <see langword="null"/>.</returns>
    private static Failure? Play(Func<Window> create, TestOptions options, List<RandomAction> actions, int stepsPerCheck)
    {
        var steps = new List<string>();
        using var app = new TestApplication(create, options with { RecordFolder = null });
        try
        {
            var explorer = new Explorer(app);
            explorer.VerifyRest();
            explorer.VerifyLayout();
            for (var i = 0; i < actions.Count && app.IsRunning; i++)
            {
                // The text is there before the action, which can throw.
                explorer.Do(actions[i], steps);
                if (app.IsRunning)
                {
                    explorer.VerifyRest();
                    if (i == actions.Count - 1 || i % stepsPerCheck == stepsPerCheck - 1)
                    {
                        explorer.VerifyLayout();
                    }
                }
            }

            return null;
        }
        catch (Exception exception)
        {
            string? record = null;
            if (options is { RecordFolder: { } folder, RecordsChanges: true })
            {
                try
                {
                    record = app.SaveRecord(folder);
                }
                catch (IOException)
                {
                    // The failure is more important.
                }
            }

            return new Failure(steps, exception, record);
        }
    }

    private void Do(RandomAction action, List<string> steps)
    {
        var windows = app.Application.Windows;
        var window = windows[action.Target % windows.Count];
        switch (action.Kind % 20)
        {
            case < 6:
                Press(window, action, steps);
                break;
            case 6 or 7:
                var place = GetPlace(window, action, out var over);
                steps.Add($"move the pointer to {over}");
                Send(window, new InputEvent { Kind = InputEventKind.PointerMoved, Position = place });
                break;
            case 8:
                place = GetPlace(window, action, out over);
                var delta = new ScrollDelta(action.Value % 5 == 0 ? 1 : 0, (action.Value % 7) - 3) { Source = ScrollSource.Wheel };
                steps.Add(Invariant($"turn the wheel by {delta.X},{delta.Y} over {over}"));
                Send(window, new InputEvent { Kind = InputEventKind.PointerMoved, Position = place });
                Send(window, new InputEvent { Kind = InputEventKind.PointerScrolled, Position = place, Scroll = delta });
                break;
            case 9:
                steps.Add("move the pointer out of the window");
                Send(window, new InputEvent { Kind = InputEventKind.PointerLeft });
                break;
            case < 14:
                PressKey(window, action, steps);
                break;
            case < 17:
                Perform(window, action, steps);
                break;
            case 17:
                ChangeWindow(window, action, steps);
                break;
            default:
                var time = TimeSpan.FromMilliseconds(action.Value % 700);
                steps.Add(Invariant($"wait {time.TotalMilliseconds} ms"));
                app.Advance(time);
                break;
        }
    }

    private void Press(Window window, RandomAction action, List<string> steps)
    {
        var place = GetPlace(window, action, out var over);
        var button = action.Value % 6 == 0 ? PointerButton.Right : PointerButton.Left;
        var held = button == PointerButton.Right ? PointerButtons.Right : PointerButtons.Left;
        var count = action.Value % 7 == 0 ? 2 : 1;
        var isDrag = action.Value % 5 == 0;
        var end = isDrag ? new PointF64(place.X + ((action.What / 7) % 81) - 40, place.Y + ((action.What / 3) % 81) - 40) : place;
        steps.Add($"{(count == 2 ? "double " : "")}{(button == PointerButton.Right ? "right " : "")}click at {over}{(isDrag ? Invariant($", and let go at {end.X:0.##},{end.Y:0.##}") : "")}");
        Send(window, new InputEvent { Kind = InputEventKind.PointerMoved, Position = place });
        for (var i = 0; i < count; i++)
        {
            Send(window, new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = button, HeldButtons = held });
            if (isDrag)
            {
                Send(window, new InputEvent { Kind = InputEventKind.PointerMoved, Position = end, HeldButtons = held });
            }

            Send(window, new InputEvent { Kind = InputEventKind.PointerReleased, Position = end, Button = button });
        }
    }

    private void PressKey(Window window, RandomAction action, List<string> steps)
    {
        if (app.TextInput is not null && action.What % 3 == 0)
        {
            var text = s_texts[action.Value % s_texts.Length].ReplaceLineEndings("");
            steps.Add($"write \"{text}\"");
            var characters = StringInfo.GetTextElementEnumerator(text);
            while (characters.MoveNext() && app.IsRunning && app.TextInput is not null)
            {
                // The one before can have moved the keyboard to another control.
                app.Type(characters.GetTextElement());
            }

            return;
        }

        var key = s_keys[action.What % s_keys.Length];
        var modifiers = s_modifiers[action.Value % s_modifiers.Length];
        steps.Add($"press {(modifiers == KeyModifiers.None ? "" : $"{modifiers} and ")}{key}");
        var before = window.FocusedVisual;
        Visual? hidden = null;
        Send(window, new InputEvent { Kind = InputEventKind.KeyDown, Key = key, Modifiers = modifiers });
        if (key == Key.Tab && window.FocusedVisual is { } visual && visual != before)
        {
            // It can have to scroll there first.
            hidden = IsSeen(visual) ? null : visual;
        }

        Send(window, new InputEvent { Kind = InputEventKind.KeyUp, Key = key, Modifiers = modifiers });
        if (hidden is { IsFocused: true })
        {
            app.Advance(TimeSpan.FromSeconds(1));
            if (hidden.IsFocused && !IsSeen(hidden))
            {
                throw new TestFailedException($"Tab has given the keyboard to {hidden}, and nobody can see it. The tree:\n{app.GetTree()}");
            }
        }
    }

    private void Perform(Window window, RandomAction action, List<string> steps)
    {
        var nodes = GetNodes(window, static node => node.Actions != SemanticActions.None);
        if (nodes.Length == 0)
        {
            steps.Add("nothing: no control has an action");
            return;
        }

        var node = nodes[action.What % nodes.Length];
        var actions = s_actions.Where(one => (node.Actions & one) != 0).ToArray();
        var what = actions[action.Value % actions.Length];
        var value = what == SemanticActions.SetValue ? s_texts[action.Value / 7 % s_texts.Length] : null;
        steps.Add($"{what}{(value is null ? "" : $" \"{value.ReplaceLineEndings("\\n")}\"")} as a screen reader, on {node}");

        // A control can refuse.
        ((ITestDriver)app).Perform(node.Target, what, value);
    }

    private void ChangeWindow(Window window, RandomAction action, List<string> steps)
    {
        var target = app.Inspector.GetNode(window);
        ITestDriver driver = app;
        switch (action.What % 6)
        {
            case 0 or 1:
                // The system lets the user go only so far.
                var (least, most) = (window.MinSize, window.MaxSize);
                var size = new SizeF64(
                    Math.Clamp(120 + (action.Value % 900), least.Width, Math.Max(least.Width, most.Width > 0 ? most.Width : double.MaxValue)),
                    Math.Clamp(80 + (action.Value / 900 % 700), least.Height, Math.Max(least.Height, most.Height > 0 ? most.Height : double.MaxValue)));
                steps.Add(Invariant($"resize the window to {size.Width},{size.Height}"));
                driver.Resize(target, size);
                break;
            case 2:
                var scale = 1 + (action.Value % 5 * .25);
                steps.Add(Invariant($"scale the window by {scale}"));
                driver.SetScale(target, scale);
                break;
            case 3:
                steps.Add("hide the window, and show it again");
                driver.ChangeState(target, WindowState.Hidden);
                driver.ChangeState(target, WindowState.None);
                break;
            case 4:
                steps.Add("work with another application, and come back");
                driver.ChangeState(target, WindowState.None);
                driver.ChangeState(target, WindowState.Active);
                break;
            default:
                app.System.IsDark = action.Value % 2 == 0;
                app.System.TextScale = 1 + (action.Value % 3 * .5);
                steps.Add(Invariant($"the system is {(app.System.IsDark == true ? "dark" : "light")}, with texts of {app.System.TextScale * 100} %"));
                break;
        }
    }

    /// <summary>Most places are over a control. A person can also miss it.</summary>
    private PointF64 GetPlace(Window window, RandomAction action, out string over)
    {
        var nodes = GetNodes(window, static node => node.IsVisible && node.Role != Role.Window);
        if (nodes.Length > 0 && action.What % 4 != 0)
        {
            var node = nodes[action.What % nodes.Length];
            var center = node.Bounds.Center;
            over = Invariant($"{node}, {center.X:0.##},{center.Y:0.##}");
            return center;
        }

        var place = new PointF64(action.What % Math.Max(1, (int)window.Size.Width), action.Value % Math.Max(1, (int)window.Size.Height));
        over = Invariant($"{place.X:0.##},{place.Y:0.##}");
        return place;
    }

    private UINode[] GetNodes(Window window, Func<UINode, bool> predicate)
        => [.. app.Inspector.Capture(new SnapshotOptions { Target = app.Inspector.GetNode(window) }).Nodes.Where(predicate)];

    /// <summary>An action before it can have closed the window.</summary>
    private void Send(Window window, InputEvent input)
    {
        if (app.IsRunning && window.Application is not null)
        {
            ((ITestDriver)app).Send(app.Inspector.GetNode(window), input);
        }
    }

    /// <summary>An application that rests shows no frame.</summary>
    private void VerifyRest()
    {
        var frames = app.FrameCount;
        app.Turn();
        if (app.FrameCount != frames)
        {
            throw new TestFailedException("The application draws again although nothing has happened.");
        }
    }

    /// <summary>Who uses the keyboard has to see where it is.</summary>
    private static bool IsSeen(Visual visual)
        => visual.IsEffectivelyVisible && visual.IsEffectivelyEnabled && SnapshotBuilder.GetVisibleBounds(visual) is { Width: > 0, Height: > 0 };

    /// <summary>Lays out and draws everything again. When this changes something, an update was forgotten before.</summary>
    private void VerifyLayout()
    {
        var before = app.Application.Windows.Select(Look).ToArray();
        foreach (var window in app.Application.Windows)
        {
            window.LayOutAgain();
        }

        app.Turn();
        var after = app.Application.Windows.Select(Look).ToArray();
        for (var i = 0; i < before.Length && i < after.Length; i++)
        {
            if (before[i].Tree != after[i].Tree)
            {
                throw new TestFailedException($"The layout is not the one of a new window, so an update was forgotten. {TreeText.Compare(after[i].Tree, before[i].Tree)}");
            }

            if (before[i].Picture is { } old && after[i].Picture is { } now && BitmapComparison.Compare(now, old) is { IsEqual: false } comparison)
            {
                throw new TestFailedException($"The picture is not the one of a new window, so something was not drawn again. {comparison}");
            }
        }
    }

    private (string Tree, Bitmap? Picture) Look(Window window)
    {
        var node = app.Inspector.GetNode(window);
        var text = new StringBuilder();
        var depths = new Dictionary<int, int>();
        foreach (var visual in app.Inspector.Capture(new SnapshotOptions { Tree = SnapshotTree.Visual, Target = node, MaxNodes = int.MaxValue }).Nodes)
        {
            var depth = depths.TryGetValue(visual.Parent, out var parent) ? parent + 1 : 0;
            depths[visual.Number] = depth;
            var (position, size) = app.Inspector.GetVisual(visual.Target) is { } it ? (it.Position, it.Size) : default;
            text.Append(' ', depth * 2).Append(CultureInfo.InvariantCulture, $"{visual} at {position} with {size}").Append('\n');
        }

        // Where something is on its way depends on the frame, and a caret begins to blink again when it is drawn again.
        var isMoving = app.Platform.NextFrame is not null || IsBlinking(window.View) || window.Layers.Any(static layer => IsBlinking(layer.View));
        return (text.ToString(), isMoving ? null : app.Inspector.Render(new PictureRequest { Target = node, ShowSecrets = true }).Bitmap);
    }

    private static bool IsBlinking(WindowView? view) => view is not null && view.Scenes.Front.NextPulse < TimeSpan.MaxValue;

    private static string Invariant(FormattableString text) => FormattableString.Invariant(text);

    private sealed record Failure(List<string> Steps, Exception Exception, string? Record);
}
