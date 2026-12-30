// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Interop;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>What a screen reader gets of a visual from the system.</summary>
/// <param name="Role">The role in the words of the system.</param>
/// <param name="Name">What it is called.</param>
/// <param name="Value">Its value or its text.</param>
/// <param name="IsFocused">Whether it has the keyboard.</param>
/// <param name="IsEnabled">Whether it can be used.</param>
/// <param name="Bounds">Its place, in the pixels or the points of the system.</param>
internal sealed record ReaderElement(string Role, string Name, string Value, bool IsFocused, bool IsEnabled, RectF64 Bounds);

/// <summary>A client of the accessibility API of the system, in the place of a screen reader.</summary>
internal abstract class RealReader : IAsyncDisposable
{
    /// <summary>Starts to listen.</summary>
    /// <exception cref="CheckSkippedException">Nobody can do it here.</exception>
    public static RealReader Create(CheckRun run) => !accesskit.TryLoad()
        ? throw new CheckSkippedException("There is no library of AccessKit for this system.")
        : OperatingSystem.IsMacOS() ? new MacReader(run) : OperatingSystem.IsLinux() ? new LinuxReader() : throw new CheckSkippedException("No screen reader is played on this system.");

    /// <summary>Gets all that is in a window, in the order of a screen reader. It is empty while the app has not told it yet.</summary>
    public abstract Task<IReadOnlyList<ReaderElement>> Read(Window window);

    /// <summary>Presses something.</summary>
    public abstract Task Press(Window window, string name);

    /// <summary>Puts the caret of a field at a place, or selects a part of its text.</summary>
    public abstract Task Select(Window window, string name, int start, int length);

    /// <summary>Gets the part of the text of a field that is selected.</summary>
    public abstract Task<(int Start, int Length)> GetSelection(Window window, string name);

    /// <summary>Gives a field another text.</summary>
    public abstract Task SetValue(Window window, string name, string value);

    /// <summary>Gets the name of what has the keyboard, as the system finds it.</summary>
    public abstract Task<string?> GetFocus(Window window);

    /// <summary>Gets whether the system tells the app that the last reader has gone, and whether the events can be read.</summary>
    public virtual bool CanLeave => false;

    /// <summary>The reader comes or goes. On macOS, its first question says that it is there.</summary>
    public virtual Task SetListening(bool isListening) => Task.CompletedTask;

    /// <summary>Gets what the app has told by itself since the last time.</summary>
    public virtual Task<IReadOnlyList<string>> GetEvents() => Task.FromResult<IReadOnlyList<string>>([]);

    public virtual ValueTask DisposeAsync() => default;
}
