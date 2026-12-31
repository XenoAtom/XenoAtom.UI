// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Testing;

/// <summary>What the user has chosen for all applications of the computer. A test changes it while the application runs.</summary>
/// <remarks>By default the system tells nothing, and each value is <see langword="null"/>. The application is quiet again after each change.</remarks>
public sealed class TestSystem
{
    private readonly TestApplication _app;
    private readonly TestPlatform _platform;

    internal TestSystem(TestApplication app, TestPlatform platform)
    {
        (_app, _platform) = (app, platform);
        platform.Clipboard = Clipboard = new TestClipboard(app);
        platform.Launcher = Launcher = new TestLauncher();
        platform.Dialogs = Dialogs = new TestDialogs(app);
        platform.Trash = Trash = new TestTrash();
        platform.ColorSampler = ColorSampler = new TestColorSampler(app);
        Drag = new TestDrag(app, platform);
    }

    /// <summary>Gets the clipboard. It is only for this application, and not the one of the computer.</summary>
    public TestClipboard Clipboard { get; }

    /// <summary>Gets what opens links and files. It only writes them down.</summary>
    public TestLauncher Launcher { get; }

    /// <summary>Gets the dialogs for files. The test answers them.</summary>
    public TestDialogs Dialogs { get; }

    /// <summary>Gets the trash. It only writes down what goes into it.</summary>
    public TestTrash Trash { get; }

    /// <summary>Gets the pipette for a color of the screen. The test answers it.</summary>
    public TestColorSampler ColorSampler { get; }

    /// <summary>Gets what the user drags from another application.</summary>
    public TestDrag Drag { get; }

    /// <summary>Gets or sets whether the user wants dark colors.</summary>
    public bool? IsDark
    {
        get => _platform.Settings.IsDark;
        set => Change(_platform.Settings with { IsDark = value });
    }

    /// <summary>Gets or sets whether the user wants strong contrasts.</summary>
    public bool? IsHighContrast
    {
        get => _platform.Settings.IsHighContrast;
        set => Change(_platform.Settings with { IsHighContrast = value });
    }

    /// <summary>Gets or sets whether the user wants less motion.</summary>
    public bool? HasReducedMotion
    {
        get => _platform.Settings.HasReducedMotion;
        set => Change(_platform.Settings with { HasReducedMotion = value });
    }

    /// <summary>Gets or sets the color with which the user marks what is active.</summary>
    public Color? Accent
    {
        get => _platform.Settings.Accent;
        set => Change(_platform.Settings with { Accent = value });
    }

    /// <summary>Gets or sets how much larger than normal the user wants texts.</summary>
    public double? TextScale
    {
        get => _platform.Settings.TextScale;
        set => Change(_platform.Settings with { TextScale = value });
    }

    /// <summary>Gets or sets how high the user wants controls and rows.</summary>
    public Density? Density
    {
        get => _platform.Settings.Density;
        set => Change(_platform.Settings with { Density = value });
    }

    /// <summary>Gets or sets how soon the second click of a double click has to come.</summary>
    public TimeSpan? DoubleClickTime
    {
        get => _platform.Settings.DoubleClickTime;
        set => Change(_platform.Settings with { DoubleClickTime = value });
    }

    /// <summary>Gets or sets how long the caret in a text is shown, and then hidden.</summary>
    public TimeSpan? CaretBlinkTime
    {
        get => _platform.Settings.CaretBlinkTime;
        set => Change(_platform.Settings with { CaretBlinkTime = value });
    }

    /// <summary>Ends the application, as the system does when the user logs out. No window is asked.</summary>
    public void Stop()
    {
        _app.Record("end the application by the system");
        _platform.Do(_platform.Sink.Stopping);
        _app.Turn();
    }

    /// <summary>The user opens files with the application, while it runs.</summary>
    /// <param name="paths">The files, or none for a second start.</param>
    /// <exception cref="ArgumentException">A path is empty.</exception>
    public void Open(params ReadOnlySpan<string> paths) => Open(new ActivationRequest { Files = new FileList(paths.ToArray()), Arguments = [.. paths] });

    /// <summary>The user opens something with the application, while it runs.</summary>
    /// <param name="request">What the system tells.</param>
    public void Open(ActivationRequest request)
    {
        _app.Record($"open {string.Join(", ", request.Arguments)} with the application");
        _platform.Do(() => _platform.Sink.Activated(request));
        _app.Turn();
    }

    private void Change(in SystemSettings settings)
    {
        _app.Record($"the settings of the system are {settings}");
        _platform.ChangeSettings(settings);
        _app.Turn();
    }
}
