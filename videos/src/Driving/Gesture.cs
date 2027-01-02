// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Mcp;

namespace Videos.Driving;

/// <summary>What a hand does without a stop: a list of steps that the app plays itself, with the time between them.</summary>
/// <remarks>The app moves the pointer with its frames, so each way is smooth, starts and ends slowly, and takes at most half a second.</remarks>
internal sealed class Gesture
{
    private readonly List<(Target? Target, InputStep Step)> _steps = [];

    /// <summary>Gets the steps, each with the place that it needs.</summary>
    public IReadOnlyList<(Target? Target, InputStep Step)> Steps => _steps;

    public Gesture Move(Target target) => Add(target, new(InputStepKind.Move));

    public Gesture Press(Target target) => Add(target, new(InputStepKind.Press));

    public Gesture Release(Target? target = null) => Add(target, new(InputStepKind.Release));

    public Gesture Click(Target target, int count = 1, string? button = null, string? modifiers = null) => Add(target, new(InputStepKind.Click, Count: count, Button: button, Modifiers: modifiers));

    /// <summary>Turns the wheel. More than 0 goes down.</summary>
    public Gesture Wheel(Target target, double delta, int count = 1, string? modifiers = null) => Add(target, new(InputStepKind.Wheel, DeltaY: delta, Count: count, Modifiers: modifiers));

    /// <summary>Presses a key, such as <c>Enter</c> or <c>Ctrl+Shift+P</c>.</summary>
    public Gesture Key(string key, int count = 1)
    {
        var parts = key.Split('+');
        var modifiers = parts[..^1].Select(static part => part == "Ctrl" ? "Control" : part).ToArray();
        return Add(null, new(InputStepKind.Key, Key: parts[^1], Modifiers: modifiers.Length == 0 ? null : string.Join(", ", modifiers), Count: count));
    }

    /// <summary>Writes a text where the keyboard is, letter by letter.</summary>
    public Gesture Type(string text) => Add(null, new(InputStepKind.Text, Text: text));

    public Gesture Wait(double seconds) => Add(null, new(InputStepKind.Wait, Seconds: seconds));

    /// <summary>Presses a button, goes from one point to the next one, and lets the button go.</summary>
    /// <param name="start">Where the button goes down.</param>
    /// <param name="way">The points, each away from the start in units of the window. A hand needs up to half a second from one to the next.</param>
    public Gesture Drag(Target start, params ReadOnlySpan<(double X, double Y)> way)
    {
        Press(start);
        foreach (var (x, y) in way)
        {
            Move(start.Plus(x, y));
        }

        return Release();
    }

    private Gesture Add(Target? target, InputStep step)
    {
        _steps.Add((target, step));
        return this;
    }
}
