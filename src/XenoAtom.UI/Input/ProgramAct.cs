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

    private ProgramAct(Window window)
    {
        (_window, _actedAt) = (window, window.PersonActedAt);
        window.PersonActedAt = null;
    }

    public static ProgramAct Begin()
    {
        // An event belongs to one window.
        return Application.CurrentOrNull?.FindActing() is { } window ? new ProgramAct(window) : default;
    }

    /// <summary>Begins only when a program has a part in what happens. What it has begun and a person ends is not an act of the person.</summary>
    public static ProgramAct BeginIf(bool isOfProgram) => isOfProgram ? Begin() : default;

    public void Dispose() => _window?.PersonActedAt = _actedAt;
}
