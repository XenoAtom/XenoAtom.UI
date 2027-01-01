// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Testing;

/// <summary>How a <see cref="TestApplication"/> runs: the display, the settings of the system, the time at the start, and the threads.</summary>
public sealed record TestOptions
{
    private static readonly TestThreads s_defaultThreads = AppContext.TryGetSwitch("XenoAtom.UI.Testing.TwoThreads", out var isOn) && isOn ? TestThreads.Two : TestThreads.One;
    private static readonly string? s_detailFolder = Environment.GetEnvironmentVariable("XENOATOM_UI_RECORD") is { Length: > 0 } path ? Path.GetFullPath(path) : null;

    private static readonly string? s_projectFolder = AppContext.GetData("XenoAtom.UI.Testing.RecordFolder") is string { Length: > 0 } folder ? Path.Combine(AppContext.BaseDirectory, folder) : null;

    /// <summary>Gets the pixels of the display in one unit. By default 1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a positive number.</exception>
    public double Scale
    {
        get;
        init
        {
            VerifyScale(value, nameof(value));
            field = value;
        }
    } = 1;

    /// <summary>Gets what the window system can do. By default all that <c>XenoAtom.UI.Testing</c> knows.</summary>
    public PlatformFeatures Features { get; init; } = TestPlatform.AllFeatures;

    /// <summary>
    /// Gets the folder for the record of a test that fails, or <see langword="null"/> for none. By default it is the one that the project names with a
    /// <c>RuntimeHostConfigurationOption</c> for <c>XenoAtom.UI.Testing.RecordFolder</c>, relative to the folder of the program, or the one of the
    /// environment variable <c>XENOATOM_UI_RECORD</c>.
    /// </summary>
    /// <remarks>
    /// A record has the last actions, the tree and a picture of each window. It is written when an exception leaves the <see langword="using"/> statement
    /// of the application, and until then it costs nothing worth mentioning.
    /// </remarks>
    public string? RecordFolder { get; init; } = s_detailFolder ?? s_projectFolder;

    /// <summary>
    /// Gets whether a record also has the tree before the last action, and the change log, which says why something has changed. By default this is so with
    /// the environment variable <c>XENOATOM_UI_RECORD</c>, to run one test again that has failed.
    /// </summary>
    /// <remarks>It makes each action slower, and the application allocates more.</remarks>
    public bool RecordsChanges { get; init; } = s_detailFolder is not null;

    /// <summary>
    /// Gets on which threads the application runs. By default <see cref="TestThreads.One"/>, or <see cref="TestThreads.Two"/> in a project that sets
    /// <c>XenoAtom.UI.Testing.TwoThreads</c> to <c>true</c> with a <c>RuntimeHostConfigurationOption</c>.
    /// </summary>
    public TestThreads Threads { get; init; } = s_defaultThreads;

    /// <summary>
    /// Gets whether a component that fails shows this in its place, as for a user. By default <see langword="false"/>: the exception comes out of the
    /// action that has caused it.
    /// </summary>
    public bool ShowsFailedParts { get; init; }

    /// <summary>
    /// Gets whether something takes time to get to its place, as for a user. By default <see langword="false"/>: after each action everything is where it belongs, so a test looks at the end, and
    /// never has to know what moves. With <see langword="true"/> controls move as <see cref="Application.Motions"/> says, and so does what the application gives a <see cref="Motion"/>.
    /// </summary>
    /// <remarks>What repeats, such as a <see cref="Controls.Spinner"/>, does so in both cases.</remarks>
    public bool HasMotion { get; init; }

    /// <summary>
    /// Gets the main modifier key for shortcuts, and how keys are written. By default <see cref="KeyboardStyle.Windows"/> on each system, so a test gives the
    /// same result everywhere.
    /// </summary>
    public KeyboardStyle KeyboardStyle { get; init; } = KeyboardStyle.Windows;

    /// <summary>
    /// Gets how numbers, dates and times are written and read. By default <see cref="CultureInfo.InvariantCulture"/> on each system, so a test gives the
    /// same result everywhere. On one thread the test itself has this culture too, until the application is disposed.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public CultureInfo Culture
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = CultureInfo.InvariantCulture;

    /// <summary>Gets the date and the time at which the test begins, for an app that shows what is from today. By default 2026-01-01, 00:00. The time zone is UTC.</summary>
    public DateTimeOffset Start { get; init; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Gets what the user has chosen for all applications, before this one starts. <see cref="TestApplication.System"/> changes it later.</summary>
    public SystemSettings SystemSettings { get; init; }

    /// <summary>Gets what connects each window with a screen reader, to test this library, or <see langword="null"/>.</summary>
    internal IScreenReaderBridge? ScreenReaders { get; init; }

    /// <summary>Gets what runs for each frame on the window thread, to test this library.</summary>
    internal Action? Presenting { get; init; }

    /// <summary>Gets what makes the presenter of a window, to test this library with a GPU.</summary>
    internal Func<Mcp.Offline.IPlayedPresenter>? CreatePresenter { get; init; }

    /// <summary>For tests and pictures of pages with photos, which a random test can open at any time. The photos are there, and load one after the other.</summary>
    internal bool WaitsForImages { get; init; }

    internal static void VerifyScale(double scale, string name)
    {
        if (!(scale > 0 && double.IsFinite(scale)))
        {
            throw new ArgumentOutOfRangeException(name, scale, "A scale is a positive number.");
        }
    }
}
