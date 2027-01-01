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
using XenoAtom.UI.Tasks;

namespace XenoAtom.UI.Testing;

/// <summary>Uses an application as a person does who tries everything, and looks after it for what is wrong in each application.</summary>
internal sealed class Explorer(TestApplication app, UpdateCheck updates, bool looksAtFocus)
{
    // An update that was forgotten shows only in the picture then, and this costs more than all the rest.
    private const int StepsPerCheck = 8;

    // A test that has failed can take longer, but not without an end.
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(20);

    // With two threads the same actions can go another way: the application sees more or fewer steps of something that scrolls, and a list keeps other rows.
    private const int TriesWithTwoThreads = 6;

    private static readonly Key[] s_keys =
    [
        Key.Tab, Key.Tab, Key.Tab, Key.Enter, Key.Space, Key.Escape, Key.Left, Key.Right, Key.Up, Key.Down, Key.Home, Key.End, Key.PageUp, Key.PageDown, Key.Backspace, Key.Delete,
        Key.F10, Key.A, Key.C, Key.S, Key.V, Key.X, Key.Z,
    ];

    private static readonly KeyModifiers[] s_modifiers = [KeyModifiers.None, KeyModifiers.None, KeyModifiers.None, KeyModifiers.Shift, KeyModifiers.Control, KeyModifiers.Control | KeyModifiers.Shift];

    private static readonly string[] s_texts = ["a", "", "12", "-1.5", "Zoë 語 🎹", new string('w', 200), "a\nb"];

    private static readonly SemanticActions[] s_actions = [.. Enum.GetValues<SemanticActions>().Where(static action => action != SemanticActions.None)];

    /// <summary>Plays random actions, and fails with a short list that still shows the failure.</summary>
    /// <param name="create">Creates the window.</param>
    /// <param name="options">How the application runs.</param>
    /// <param name="seed">Chooses the actions.</param>
    /// <param name="count">The number of actions.</param>
    /// <param name="looksAtFocus">Whether it is a failure when nobody can see the keyboard after Tab.</param>
    public static void Run(Func<Window> create, TestOptions options, int seed, int count, bool looksAtFocus)
    {
        var actions = RandomAction.Create(new Random(seed), count);
        if (Play(create, looksAtFocus, options, actions, StepsPerCheck) is not { } failure)
        {
            return;
        }

        var start = Stopwatch.GetTimestamp();
        actions = actions[..failure.Steps.Count];

        // It is quicker with one check at the end. But a new layout in between can be a part of the failure.
        var stepsPerCheck = int.MaxValue;
        var isShort = true;
        var tries = 1;
        var isRepeated = Fails(actions, options);
        if (!isRepeated)
        {
            stepsPerCheck = StepsPerCheck;
            isRepeated = Fails(actions, options);
            if (!isRepeated && options.Threads == TestThreads.Two)
            {
                tries = TriesWithTwoThreads;
                isRepeated = FailsSometimes(actions, options);
            }
        }

        if (isRepeated)
        {
            actions = RandomAction.Shorten(actions, fewer => Stopwatch.GetElapsedTime(start) < s_patience && FailsSometimes(fewer, options));
            isShort = Stopwatch.GetElapsedTime(start) < s_patience;
            if (options.RecordFolder is not null)
            {
                // The last time with all that a record can have.
                FailsSometimes(actions, options with { RecordsChanges = true });
            }
        }

        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"The application fails after {failure.Steps.Count} actions of the seed {seed}: {failure.Exception.Message}");
        if (!isRepeated)
        {
            text.Append("\nA new application does not fail after the same actions, so the list is not made shorter. ");
            text.Append(options.Threads == TestThreads.Two ? "With two threads they can go another way each time: play this seed several times. If that does not help, does the function" : "Does the function")
                .Append(" that creates the window use something from the run before, or another thread?");
        }
        else if (tries > 1)
        {
            text.Append("\nWith two threads it does not fail each time, so some of the actions may not be necessary.");
        }

        if (!isShort)
        {
            text.Append(CultureInfo.InvariantCulture, $"\nAfter {s_patience.TotalSeconds} seconds the list was not made shorter any more, so some of the actions may not be necessary.");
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

        bool FailsSometimes(List<RandomAction> list, TestOptions how)
        {
            for (var i = 0; i < tries && (i == 0 || Stopwatch.GetElapsedTime(start) < s_patience); i++)
            {
                if (Fails(list, how))
                {
                    return true;
                }
            }

            return false;
        }

        // Without some actions, another failure can come. It is not the one to tell.
        bool Fails(List<RandomAction> list, TestOptions how)
        {
            if (Play(create, looksAtFocus, how, list, stepsPerCheck) is not { } other || other.Kind != failure.Kind)
            {
                return false;
            }

            failure = other;
            return true;
        }
    }

    /// <summary>Plays actions in a new application.</summary>
    /// <returns>What has failed, or <see langword="null"/>.</returns>
    private static Failure? Play(Func<Window> create, bool looksAtFocus, TestOptions options, List<RandomAction> actions, int stepsPerCheck)
    {
        var steps = new List<string>();
        using var app = new TestApplication(create, options with { RecordFolder = null }) { WaitsForOtherWork = true };
        try
        {
            var updates = new UpdateCheck(app.Inspector);
            app.Turn();
            var explorer = new Explorer(app, updates, looksAtFocus);
            explorer.VerifyRest();
            explorer.VerifyLayout();
            for (var i = 0; i < actions.Count && app.IsRunning; i++)
            {
                // The text is there before the action, which can throw.
                explorer.Do(actions[i], steps);
                if (app.IsRunning)
                {
                    if (options.WaitsForImages)
                    {
                        app.WaitForImages();
                    }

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
        var windows = app.Application.SystemWindows;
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

    private void PressKey(Window chosen, RandomAction action, List<string> steps)
    {
        // The system gives keys to the active window. To use another one, a person goes there first.
        var windows = app.Application.SystemWindows;
        if (windows.Count > 1 && !chosen.IsActive)
        {
            steps.Add($"work with the window \"{chosen.Title}\"");
            ((ITestDriver)app).Activate(app.Inspector.GetNode(chosen));
            return;
        }

        var window = chosen;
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
        var (before, picture) = (window.FocusedVisual, key == Key.Tab ? Draw(window) : null);
        Send(window, new InputEvent { Kind = InputEventKind.KeyDown, Key = key, Modifiers = modifiers });
        var focused = key == Key.Tab && window.FocusedVisual is { } visual && visual != before ? visual : null;
        Send(window, new InputEvent { Kind = InputEventKind.KeyUp, Key = key, Modifiers = modifiers });
        if (focused is null || !focused.IsFocused || !looksAtFocus)
        {
            return;
        }

        if (!IsSeen(focused) || !HasChanged(window, picture, focused, before))
        {
            // It can have to scroll there first, or a popup still fades in around it or fades out over it.
            steps[^1] += ", and wait 1000 ms";
            app.Advance(TimeSpan.FromSeconds(1));
            if (focused.IsFocused && IsSeen(focused) && !HasChanged(window, picture, focused, before))
            {
                // It can have had the keyboard a moment ago, and its mark was still there in the picture. Or it has come in the place of the last one and looks like it, such as
                // the field in the next tab, or in the row above after the list has scrolled. So look at it without the keyboard.
                app.Run(() => window.SetFocus(null));
                app.Advance(TimeSpan.FromSeconds(1));
                (picture, before) = (Draw(window), null);
                app.Run(() => window.SetFocus(focused));
                app.Advance(TimeSpan.FromSeconds(1));
            }
        }

        if (focused.IsFocused && (!IsSeen(focused) || !HasChanged(window, picture, focused, before)))
        {
            throw new TestFailedException($"Tab has given the keyboard to {focused}, and nobody can see it. The tree:\n{app.GetTree()}");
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
        var value = what switch
        {
            SemanticActions.SetValue => s_texts[action.Value / 7 % s_texts.Length],

            // Also one after the last item, which the list refuses.
            SemanticActions.GoToItem => (action.Value / 7 % ((node.ItemCount ?? 0) + 1)).ToString(CultureInfo.InvariantCulture),
            _ => null,
        };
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
                var size = window.LimitSize(new SizeF64(120 + (action.Value % 900), 80 + (action.Value / 900 % 700)));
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
                ChangeState(WindowState.Hidden);
                ChangeState(WindowState.None);
                break;
            case 4:
                steps.Add("work with another application, and come back");
                ChangeState(WindowState.None);
                ChangeState(WindowState.Active);
                break;
            default:
                var (isDark, textScale) = (action.Value % 2 == 0, 1 + (action.Value % 3 * .5));
                steps.Add(Invariant($"the system is {(isDark ? "dark" : "light")}, with texts of {textScale * 100} %"));
                app.System.IsDark = isDark;
                app.System.TextScale = textScale;
                break;
        }

        // The application can close a window that nobody looks at.
        void ChangeState(WindowState state)
        {
            if (app.IsRunning && window.Application is not null)
            {
                driver.ChangeState(target, state);
            }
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
            app.Send(app.Inspector.GetNode(window), input);
        }
    }

    /// <summary>An application that rests shows no frame.</summary>
    internal void VerifyRest()
    {
        // Work on a thread of its own tells how far it is, and that it has ended, whenever it likes.
        var (frames, reports) = (app.FrameCount, CountReports());
        app.Turn();
        if (app.FrameCount != frames && CountReports() == reports)
        {
            throw new TestFailedException("The application draws again although nothing has happened.");
        }

        foreach (var window in app.Application.SystemWindows)
        {
            updates.Verify(window, app.Platform.IsMoving(window));
        }

        (int LiveRuns, int WorkingTasks) CountReports()
            => (app.Application.Loop.LiveRuns, app.Application.Tasks is TaskBoard tasks ? tasks.All.Count(static task => task.IsWorking) : 0);
    }

    /// <summary>Who uses the keyboard has to see where it is.</summary>
    private static bool IsSeen(Visual visual)
        => visual.IsEffectivelyVisible && visual.IsEffectivelyEnabled && SnapshotBuilder.GetVisibleBounds(visual) is { Width: > 0, Height: > 0 };

    /// <summary>Gets whether something is drawn in another way where a visual is now. Something else can lie over it, and then nothing changes.</summary>
    /// <param name="window">The window.</param>
    /// <param name="before">What was there before.</param>
    /// <param name="visual">The visual that has the keyboard now.</param>
    /// <param name="last">The one that had it. Its mark is gone, and this says nothing about the new one.</param>
    private bool HasChanged(Window window, Bitmap? before, Visual visual, Visual? last)
    {
        var bounds = SnapshotBuilder.GetVisibleBounds(visual).Inflate(PictureRequest.DefaultPadding);
        if (before is null || !window.Bounds.Contains(SnapshotBuilder.GetVisibleBounds(visual)) || SnapshotBuilder.FindOver(visual, SnapshotBuilder.GetVisibleBounds(visual)) is not null || Draw(window) is not { } after || after.Size != before.Size)
        {
            // It is in a popup with a window of its own, or a screen reader has gone behind an open menu.
            return true;
        }

        var old = last is { SystemWindow: not null } && !last.IsSelfOrAround(visual) && !visual.IsSelfOrAround(last) ? SnapshotBuilder.GetVisibleBounds(last).Inflate(PictureRequest.DefaultPadding) : default;
        if (old.Contains(bounds.TopLeft) && old.Contains(new PointF64(bounds.Right - .5, bounds.Bottom - .5)))
        {
            // The new one lies over the last one. The mark of that one is at its edge, and far from here.
            old = default;
        }

        var bytesPerPixel = after.Pixels.Length / (after.Size.Width * after.Size.Height);
        for (var y = Math.Max(0, (int)(bounds.Top * window.Scale)); y < Math.Min(after.Size.Height, bounds.Bottom * window.Scale); y++)
        {
            var one = before.GetRow(y);
            var other = after.GetRow(y);
            for (var x = Math.Max(0, (int)(bounds.Left * window.Scale)); x < Math.Min(after.Size.Width, bounds.Right * window.Scale); x++)
            {
                if (!one.Slice(x * bytesPerPixel, bytesPerPixel).SequenceEqual(other.Slice(x * bytesPerPixel, bytesPerPixel)) && !old.Contains(new PointF64((x + .5) / window.Scale, (y + .5) / window.Scale)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Draws a window as it is now. A caret begins to blink again when it is drawn again, so it is always there.</summary>
    private Bitmap? Draw(Window window)
        => app.Inspector.Render(new PictureRequest { Target = app.Inspector.GetNode(window), ShowSecrets = true, RestsPulses = true }).Bitmap;

    /// <summary>Lays out and draws everything again. When this changes something, an update was forgotten before.</summary>
    private void VerifyLayout()
    {
        // Another thread can change something between the two layouts, such as work that ends. Then they say nothing. Work that never rests is not worth more tries.
        for (var tries = 0; tries < 5; tries++)
        {
            var others = CountOthers();
            if (FindForgotten() is not { } problem)
            {
                return;
            }

            if (CountOthers() == others)
            {
                throw new TestFailedException(problem);
            }
        }

        (int Posts, int LiveRuns) CountOthers() => (app.Application.Loop.OtherPosts, app.Application.Loop.LiveRuns);
    }

    /// <summary>Compares the windows with what they are after a new layout.</summary>
    /// <returns>What is not the same, or <see langword="null"/>.</returns>
    private string? FindForgotten()
    {
        // What moves is somewhere else since the last frame. With the next one something else can be under the mouse, and a hint can open. So this one comes first.
        // The picture lets rest what repeats, but not what passes places at their moments.
        foreach (var window in app.Application.SystemWindows)
        {
            if (app.Platform.IsMoving(window) || window.Motions.Main.LastScene is { HasWays: true })
            {
                window.InvalidateScene();
            }
        }

        app.Turn();
        var before = app.Application.SystemWindows.Select(Look).ToArray();
        foreach (var window in app.Application.SystemWindows)
        {
            window.LayOutAgain();
        }

        app.Turn();
        var after = app.Application.SystemWindows.Select(Look).ToArray();
        for (var i = 0; i < before.Length && i < after.Length; i++)
        {
            if (before[i].Tree != after[i].Tree)
            {
                return $"The layout is not the one of a new window, so an update was forgotten. {TreeText.Compare(after[i].Tree, before[i].Tree)}";
            }

            if (before[i].Picture is { } old && after[i].Picture is { } now && BitmapComparison.Compare(now, old) is { IsEqual: false } comparison)
            {
                return $"The picture is not the one of a new window, so something was not drawn again. {comparison}";
            }
        }

        return null;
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

        // Where something is on its way depends on the frame.
        return (text.ToString(), app.Platform.IsMoving(window) ? null : Draw(window));
    }

    private static string Invariant(FormattableString text) => FormattableString.Invariant(text);

    private sealed record Failure(List<string> Steps, Exception Exception, string? Record)
    {
        /// <summary>Gets what makes two failures the same: what is wrong, or the exception and its place in the code.</summary>
        public string Kind { get; } = Exception is TestFailedException ? Exception.Message.Split(". ")[0] : $"{Exception.GetType()} {Exception.StackTrace?.Split('\n')[0]}";
    }
}
