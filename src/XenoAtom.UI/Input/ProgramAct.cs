// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>
/// While this lasts, what happens is the act of a program: code can run because of something else that a person has done, in this window or in another one.
/// </summary>
internal readonly ref struct ProgramAct : IDisposable
{
    private readonly Window? _window;
    private readonly TimeSpan? _actedAt;

    // A handler can use a control of another window for a person, as a screen reader does.
    private readonly List<(Window Window, TimeSpan? ActedAt)>? _others;

    private ProgramAct(Application application, Window window)
    {
        (_window, _actedAt) = (window, window.PersonActedAt);
        window.PersonActedAt = null;
        while (application.FindActing() is { } other)
        {
            (_others ??= []).Add((other, other.PersonActedAt));
            other.PersonActedAt = null;
        }
    }

    public static ProgramAct Begin()
        => Application.CurrentOrNull is { } application && application.FindActing() is { } window ? new ProgramAct(application, window) : default;

    /// <summary>Begins only when a program has a part in what happens. What it has begun and a person ends is not an act of the person.</summary>
    public static ProgramAct BeginIf(bool isOfProgram) => isOfProgram ? Begin() : default;

    public void Dispose()
    {
        _window?.PersonActedAt = _actedAt;
        if (_others is { } others)
        {
            foreach (var (window, actedAt) in others)
            {
                window.PersonActedAt = actedAt;
            }
        }
    }
}
