// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.LongRuns;

/// <summary>Where the app runs: without a window, or in windows of the system. The player calls it from one thread.</summary>
internal interface IStage
{
    /// <summary>Gets the app. Only <see cref="Do"/> may use its visuals.</summary>
    Application Application { get; }

    /// <summary>Runs something as code of the app, and waits for it.</summary>
    T Do<T>(Func<T> action);

    /// <summary>Plays the pointer or a key. The place is in units of the window, also over a popup with a window of its own.</summary>
    void Send(Window window, InputEvent input);

    /// <summary>Writes a text into the control that takes one.</summary>
    void Write(Window window, string text);

    /// <summary>Lets the time go on.</summary>
    void Pass(TimeSpan time);

    /// <summary>Shows the window on a display with another scale, when the stage can do this.</summary>
    void SetScale(Window window, double scale);

    void Resize(Window window, SizeF64 size);

    void ChangeState(Window window, WindowState state);

    /// <summary>Lets go of the pictures of letters that are kept for the next frames. There can be 64 MB of them, and they grow for hours, so they would hide what grows without end.</summary>
    void ForgetLetters();

    /// <summary>Changes what the user has chosen for all apps, when the stage can do this.</summary>
    void SetSystem(bool isDark, bool isHighContrast, double textScale, bool hasReducedMotion);
}
