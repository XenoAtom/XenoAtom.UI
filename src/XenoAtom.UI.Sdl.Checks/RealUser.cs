// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>Input that comes through the window system, as the one of a person, and pictures of what the system shows.</summary>
internal abstract class RealUser(CheckRun run) : IDisposable
{
    /// <summary>Ends what this user has on the computer.</summary>
    public virtual void Dispose()
    {
    }

    protected CheckRun Run => run;

    /// <summary>Gets the user for the window system that SDL has chosen.</summary>
    public static RealUser Create(CheckRun run) => run.Platform.Driver switch
    {
        "x11" => new X11User(run),
        "cocoa" => new MacUser(run),
        "windows" => new WindowsUser(run),
        "wayland" when OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("CHECK_PLACE") is { } place => new WaylandUser(run, place),
        _ => new NoUser(run),
    };

    /// <summary>Moves the pointer to a place in the content of a window, in units.</summary>
    public abstract void Move(Window window, PointF64 position);

    /// <summary>Gets whether the system would give a click at a place to the content of the window, and not to a part of its own.</summary>
    public virtual bool ReachesContent(Window window, PointF64 position) => true;

    /// <summary>Moves the pointer to a place on the screen, in pixels.</summary>
    public virtual void MoveOnScreen(int x, int y) => throw new CheckSkippedException("Only the X server moves the pointer of the screen.");

    public abstract void Press(PointerButton button);

    public abstract void Release(PointerButton button);

    /// <summary>Turns the wheel. Down is positive.</summary>
    public abstract void Wheel(int steps);

    /// <summary>Presses a key and lets it go.</summary>
    public abstract void Type(Key key);

    /// <summary>Presses a key together with Shift or Control.</summary>
    public virtual void Type(Key key, KeyModifiers modifiers) => throw new CheckSkippedException("No program presses a key with a modifier here.");

    /// <summary>Presses a key and holds it, or lets it go.</summary>
    public virtual void Hold(Key key, bool isDown) => throw new CheckSkippedException("No program holds a key here.");

    /// <summary>Gets whether <see cref="HoldAlt"/> works.</summary>
    public virtual bool CanHoldAlt => false;

    /// <summary>Presses Alt, or lets it go.</summary>
    public virtual void HoldAlt(bool isDown) => throw new CheckSkippedException("No program presses Alt here.");

    /// <summary>Gets or sets the text in the clipboard, with another program.</summary>
    public virtual string Clipboard
    {
        get => throw new CheckSkippedException("No other program uses the clipboard here.");
        set => throw new CheckSkippedException("No other program uses the clipboard here.");
    }

    /// <summary>Gets one format of the clipboard, with another program.</summary>
    public virtual byte[] GetClipboard(string format) => throw new CheckSkippedException("No other program uses the clipboard here.");

    /// <summary>Puts one format into the clipboard, with another program.</summary>
    public virtual void SetClipboard(string format, byte[] bytes) => throw new CheckSkippedException("No other program uses the clipboard here.");

    /// <summary>Changes the size of the content, as a user or the window manager does, in units.</summary>
    public abstract void Resize(Window window, SizeF64 size);

    /// <summary>Changes the size of the content many times, and does not wait until the window has it.</summary>
    public virtual void Resize(Window window, ReadOnlySpan<SizeF64> sizes)
    {
        foreach (var size in sizes)
        {
            Resize(window, size);
        }
    }

    /// <summary>Makes a window larger while it cannot draw, and takes a picture of it.</summary>
    /// <param name="window">The window.</param>
    /// <param name="size">The new size in units, or <see langword="null"/> for as large as the display.</param>
    /// <param name="background">The color that the new part must have, for a user who takes no picture.</param>
    /// <returns>The picture, or <see langword="null"/> where the user has compared the color in another way.</returns>
    public virtual Bitmap? TakeLarger(Window window, SizeF64? size, ColorRgba8 background) => throw new CheckSkippedException("No program changes the size of this window while it cannot draw.");

    /// <summary>Gives a window that is as large as the display its size again.</summary>
    public virtual void Restore(Window window) => throw new CheckSkippedException("No program can play the user here.");

    /// <summary>Clicks on the button that closes the window.</summary>
    public abstract void Close(Window window);

    /// <summary>Takes a picture of the content of a window from the screen, or <see langword="null"/> where a program cannot do it.</summary>
    public abstract Bitmap? TakePicture(Window window);

    /// <summary>Gets the parts of <see cref="TakePicture"/> that the system draws and not the application, in units of the window.</summary>
    public virtual IReadOnlyList<RectF64> GetSystemParts(Window window) => [];

    /// <summary>Takes a picture of the whole screen, or <see langword="null"/> where a program cannot do it. The window lies on white.</summary>
    public virtual Bitmap? TakeScreen() => null;

    public void Click(Window window, PointF64 position)
    {
        Move(window, position);
        Click(PointerButton.Left);
    }

    /// <summary>Clicks where the pointer is.</summary>
    public void Click(PointerButton button)
    {
        Press(button);

        // As long as a person holds it. On X11 with a window manager that looks at each click first, SDL gets a click twice when it ends within 2 ms.
        Thread.Sleep(50);
        Release(button);
    }

    public void Click(Visual visual) => Click(visual.Window!, GetCenter(visual));

    public static PointF64 GetCenter(Visual visual)
    {
        var position = visual.GetPositionInWindow();
        return new PointF64(position.X + (visual.Size.Width / 2), position.Y + (visual.Size.Height / 2));
    }

    /// <summary>Gets whether a window can become active. On a Mac with a locked screen it cannot.</summary>
    public virtual bool CanActivate => true;

    /// <summary>Gets whether a program can bring back its window from the task bar. With Wayland only the user can.</summary>
    public virtual bool CanRestore => true;

    /// <summary>Changes how large the desktop shows everything.</summary>
    public virtual void SetScale(double scale) => throw new CheckSkippedException("No program changes the scale of this desktop.");

    protected SDL_Window GetHandle(Window window) => run.Platform.Get(window).Inner.NativeWindow;

    /// <summary>Runs something on the window thread, and waits for it. SDL and the system want most calls there.</summary>
    protected T Ask<T>(Func<T> action) => run.Platform.Do(action).GetAwaiter().GetResult();

    /// <summary>Runs a program and gets what it writes.</summary>
    protected static byte[] Execute(string program, params string[] arguments)
    {
        var info = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        using var process = Process.Start(info) ?? throw new CheckFailedException($"{program} does not start.");
        using var output = new MemoryStream();
        var errors = process.StandardError.ReadToEndAsync();
        process.StandardOutput.BaseStream.CopyTo(output);
        process.WaitForExit();
        return process.ExitCode == 0 ? output.ToArray() : throw new CheckFailedException($"{program} {string.Join(' ', arguments)}: {errors.Result}");
    }

    protected static string Text(double value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>There is no way to send input to this window system from outside, such as Wayland with Weston, or nobody has written it.</summary>
internal class NoUser(CheckRun run) : RealUser(run)
{
    // A compositor without a screen has no keyboard.
    public override bool CanActivate => false;

    public override bool CanRestore => false;

    public override void Move(Window window, PointF64 position) => throw Skip();

    public override void Press(PointerButton button) => throw Skip();

    public override void Release(PointerButton button) => throw Skip();

    public override void Wheel(int steps) => throw Skip();

    public override void Type(Key key) => throw Skip();

    public override void Resize(Window window, SizeF64 size) => throw Skip();

    public override void Close(Window window) => throw Skip();

    public override Bitmap? TakePicture(Window window) => null;

    private CheckSkippedException Skip() => new($"No program can play the user with {Run.Platform.Driver}.");
}
