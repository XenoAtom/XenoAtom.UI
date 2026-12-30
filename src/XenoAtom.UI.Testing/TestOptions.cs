// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Testing;

/// <summary>How a <see cref="TestApplication"/> runs.</summary>
public sealed record TestOptions
{
    private static readonly TestThreads s_defaultThreads = AppContext.TryGetSwitch("XenoAtom.UI.Testing.TwoThreads", out var isOn) && isOn ? TestThreads.Two : TestThreads.One;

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
    /// Gets the main modifier key for shortcuts, and how keys are written. By default <see cref="KeyboardStyle.Windows"/> on each system, so a test gives the
    /// same result everywhere.
    /// </summary>
    public KeyboardStyle KeyboardStyle { get; init; } = KeyboardStyle.Windows;

    /// <summary>Gets what the user has chosen for all applications, before this one starts. <see cref="TestApplication.System"/> changes it later.</summary>
    public SystemSettings SystemSettings { get; init; }

    /// <summary>Gets what runs for each frame on the window thread, to test this library.</summary>
    internal Action? Presenting { get; init; }

    internal static void VerifyScale(double scale, string name)
    {
        if (!(scale > 0 && double.IsFinite(scale)))
        {
            throw new ArgumentOutOfRangeException(name, scale, "A scale is a positive number.");
        }
    }
}
