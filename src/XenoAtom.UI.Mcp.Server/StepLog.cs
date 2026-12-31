// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Mcp.Server;

/// <summary>What an agent has done with one application, as lines of a test. It is still there after the application has ended, because a crash is worth a test.</summary>
internal sealed class StepLog(InspectedAppEntry app)
{
    private const int MaxSteps = 500;

    private readonly Queue<TestStep> _steps = new();

    public InspectedAppEntry App { get; } = app;

    /// <summary>Gets the number of steps that were too old to be kept.</summary>
    public int Forgotten { get; private set; }

    public IReadOnlyCollection<TestStep> Steps => _steps;

    /// <summary>Gets the modifier keys that are still down after the last step.</summary>
    public KeyModifiers HeldKeys { get; private set; }

    public void Add(TestStep step)
    {
        if (_steps.Count == MaxSteps)
        {
            _steps.Dequeue();
            Forgotten++;
        }

        _steps.Enqueue(step);
        HeldKeys = step.HeldKeys;
    }
}

/// <summary>A step of a test.</summary>
/// <param name="Code">The statement, or a comment when this cannot be written as code.</param>
/// <param name="LocalCode">Another statement for a test that has the application in its own process.</param>
/// <param name="HeldKeys">The modifier keys that are still down after it.</param>
internal readonly record struct TestStep(string Code, string? LocalCode = null, KeyModifiers HeldKeys = KeyModifiers.None);
