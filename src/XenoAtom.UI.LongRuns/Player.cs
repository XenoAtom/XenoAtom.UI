// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.LongRuns;

/// <summary>Somebody who does anything: clicks, drags, scrolls, writes, and changes the look, the size and the display.</summary>
internal sealed class Player(IStage stage, Random random, Window main, TextWriter? steps)
{
    private const int KeptSteps = 60;

    private static readonly Key[] s_keys =
    [
        Key.Tab, Key.Tab, Key.Enter, Key.Space, Key.Escape, Key.Up, Key.Down, Key.Down, Key.Left, Key.Right, Key.PageUp, Key.PageDown, Key.Home, Key.End, Key.Backspace, Key.Delete,
        Key.A, Key.C, Key.F, Key.K, Key.V, Key.X, Key.Z,
    ];

    private static readonly KeyModifiers[] s_modifiers = [KeyModifiers.None, KeyModifiers.None, KeyModifiers.None, KeyModifiers.Shift, KeyModifiers.Control];

    private static readonly string[] s_texts = ["a", "12", "-1.5", "Zoë 語 🎹", "a longer text with some words", "()", "    "];

    private static readonly SemanticActions[] s_actions = [.. Enum.GetValues<SemanticActions>().Where(static action => action != SemanticActions.None)];

    private readonly Queue<string> _steps = new();

    // Of the window in which the last action was played.
    private string _title = "";

    public long ActionCount { get; private set; }

    /// <summary>Gets what was done last, for the message of a failure.</summary>
    public string LastSteps => string.Join('\n', _steps);

    /// <summary>Plays one action in one of the windows that come and go. Returns whether there was one.</summary>
    public bool Play()
    {
        var number = random.Next();
        (var window, var size, _title) = stage.Do(() =>
        {
            var windows = stage.Application.SystemWindows.Where(other => other != main).ToArray();
            var chosen = windows.Length == 0 ? null : Array.Find(windows, static other => other.IsActive) is { } active && number % 4 != 0 ? active : windows[number % windows.Length];
            return (chosen, chosen?.Size ?? default, chosen?.Title ?? "");
        });
        if (window is null)
        {
            return false;
        }

        ActionCount++;
        switch (random.Next(24))
        {
            case < 8:
                Click(window, size);
                break;
            case < 11:
                var place = GetPlace(window, size);
                Send(window, new InputEvent { Kind = InputEventKind.PointerMoved, Position = place }, "move the pointer to");
                Send(window, new InputEvent { Kind = InputEventKind.PointerScrolled, Position = place, Scroll = new ScrollDelta(random.Next(6) == 0 ? 1 : 0, random.Next(-3, 6)) { Source = ScrollSource.Wheel } }, "turn the wheel at");
                break;
            case < 17:
                PressKey(window);
                break;
            case < 19:
                Perform(window);
                break;
            case < 22:
                var time = TimeSpan.FromMilliseconds(random.Next(400));
                Note(string.Create(CultureInfo.InvariantCulture, $"wait {time.TotalMilliseconds} ms"));
                stage.Pass(time);
                break;
            case 22:
                ChangeWindow(window);
                break;
            default:
                ChangeLook();
                break;
        }

        return true;
    }

    public void Note(string step)
    {
        if (_steps.Count == KeptSteps)
        {
            _steps.Dequeue();
        }

        _steps.Enqueue(step);
        steps?.WriteLine(step);
    }

    private void Click(Window window, SizeF64 size)
    {
        var place = GetPlace(window, size);
        var (button, held) = random.Next(8) == 0 ? (PointerButton.Right, PointerButtons.Right) : (PointerButton.Left, PointerButtons.Left);
        var end = random.Next(5) == 0 ? new PointF64(place.X + random.Next(-80, 81), place.Y + random.Next(-80, 81)) : place;
        Send(window, new InputEvent { Kind = InputEventKind.PointerMoved, Position = place }, "move the pointer to");
        for (var i = random.Next(6) == 0 ? 0 : 1; i < 2; i++)
        {
            Send(window, new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = button, HeldButtons = held }, "press at");
            if (end != place)
            {
                Send(window, new InputEvent { Kind = InputEventKind.PointerMoved, Position = end, HeldButtons = held }, "drag to");
            }

            Send(window, new InputEvent { Kind = InputEventKind.PointerReleased, Position = end, Button = button }, "let go at");
        }
    }

    private void PressKey(Window window)
    {
        if (random.Next(3) == 0)
        {
            var text = s_texts[random.Next(s_texts.Length)];
            Note($"write \"{text}\"");
            stage.Write(window, text);
            return;
        }

        var (key, modifiers) = (s_keys[random.Next(s_keys.Length)], s_modifiers[random.Next(s_modifiers.Length)]);
        Note($"press {modifiers} {key}");
        stage.Send(window, new InputEvent { Kind = InputEventKind.KeyDown, Key = key, Modifiers = modifiers });
        stage.Send(window, new InputEvent { Kind = InputEventKind.KeyUp, Key = key, Modifiers = modifiers });
    }

    // As a screen reader does it: this also reaches what is scrolled away.
    private void Perform(Window window)
    {
        var (number, which) = (random.Next(), random.Next());
        var text = s_texts[random.Next(s_texts.Length)];
        Note(stage.Do(() =>
        {
            var inspector = AppInspector.Get(stage.Application);
            var nodes = GetNodes(window, static node => node.Actions != SemanticActions.None);
            if (nodes.Length == 0)
            {
                return "no control has an action";
            }

            var node = nodes[number % nodes.Length];
            var actions = Array.FindAll(s_actions, action => (node.Actions & action) != 0);
            var action = actions[which % actions.Length];
            var value = action switch
            {
                SemanticActions.SetValue => text,
                SemanticActions.GoToItem => (which % Math.Max(1, node.ItemCount ?? 1)).ToString(CultureInfo.InvariantCulture),
                _ => null,
            };
            inspector.Perform(node.Target, action, value, ActionOrigin.ScreenReader);
            return $"{action} on {node}";
        }));
    }

    private void ChangeWindow(Window window)
    {
        switch (random.Next(5))
        {
            case 0 or 1:
                var size = new SizeF64(random.Next(420, 1300), random.Next(360, 900));
                Note(string.Create(CultureInfo.InvariantCulture, $"resize to {size}"));
                stage.Resize(window, size);
                break;
            case 2 or 3:
                var scale = 1 + (random.Next(5) * .25);
                Note(string.Create(CultureInfo.InvariantCulture, $"a display with the scale {scale}"));
                stage.SetScale(window, scale);
                break;
            default:
                Note("hide the window and show it again");
                stage.ChangeState(window, WindowState.Hidden);
                stage.Pass(TimeSpan.FromMilliseconds(100));
                stage.ChangeState(window, WindowState.None);
                break;
        }
    }

    private void ChangeLook()
    {
        var number = random.Next(4);
        var (theme, density, accent, isRightToLeft) = (random.Next(3), (Density)random.Next(3), random.Next(360), random.Next(3) == 0);
        Note($"another look: {number} {theme} {density} {isRightToLeft}");
        switch (number)
        {
            case 0:
                stage.SetSystem(isDark: theme == 0, isHighContrast: theme == 2, textScale: 1 + ((int)density * .25), hasReducedMotion: isRightToLeft);
                break;
            case 1:
                stage.Do(() => stage.Application.Use(isRightToLeft ? new OtherStrings() : new UIStrings()));
                break;
            default:
                stage.Do(() =>
                {
                    var next = theme switch { 0 => Theme.Nocturne, 1 => Theme.Aubade, _ => Theme.Marcato };
                    stage.Application.Use((next with { Density = density }).WithAccent(Color.FromOklch(.7, .15, accent)));
                    stage.Application.Motions = accent % 4 == 0 ? MotionSettings.None : MotionSettings.Default with { Scroll = accent % 4 == 1 ? Motion.Eighth : Motion.None };
                    foreach (var window in stage.Application.SystemWindows)
                    {
                        // The window of a pane that floats follows the window of its DockView.
                        if (!window.Bind.FlowDirection.IsBound)
                        {
                            window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
                        }
                    }

                    return true;
                });
                break;
        }
    }

    private void Send(Window window, InputEvent input, string what)
    {
        Note(string.Create(CultureInfo.InvariantCulture, $"{what} {input.Position.X:0},{input.Position.Y:0} of {_title}"));
        stage.Send(window, input);
    }

    // Mostly the middle of a control. A person can also miss it.
    private PointF64 GetPlace(Window window, SizeF64 size)
    {
        var (x, y, number) = (random.NextDouble() * size.Width, random.NextDouble() * size.Height, random.Next());
        return number % 4 == 0
            ? new PointF64(x, y)
            : stage.Do(() => GetNodes(window, static node => node.IsVisible && node.Role != Role.Window) is { Length: > 0 } nodes ? nodes[number % nodes.Length].Bounds.Center : new PointF64(x, y));
    }

    private UINode[] GetNodes(Window window, Func<UINode, bool> predicate)
        => window.Application is null ? [] : [.. AppInspector.Get(stage.Application) is var inspector ? inspector.Capture(new SnapshotOptions { Target = inspector.GetNode(window) }).Nodes.Where(predicate) : []];

    /// <summary>The words of another language, which are longer.</summary>
    private sealed class OtherStrings : UIStrings
    {
        public override string Copy => "In die Zwischenablage kopieren";

        public override string Paste => "Aus der Zwischenablage einfügen";

        public override string TryAgain => "Noch einmal versuchen";
    }
}
