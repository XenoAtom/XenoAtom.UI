// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Globalization;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Hosting;

/// <summary>What an application says about itself at its start.</summary>
/// <remarks>
/// <code>
/// Application.Run(Desktop.Vulkan, new ApplicationInfo { AppId = "com.example.counter", Name = "Counter" }, () => new Window("Counter"));
/// </code>
/// </remarks>
public sealed record ApplicationInfo
{
    private static readonly SearchValues<char> s_idCharacters = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789.-_");

    /// <summary>
    /// Gets the id, such as <c>com.example.counter</c>, or <see langword="null"/>. It names the folders of the application, groups its windows in the
    /// task bar, and finds an application that already runs. Without one, the framework remembers nothing between two runs.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The value is empty, starts or ends with a dot, or has a character that is not a letter of ASCII, a digit, a dot, a hyphen or an underscore.
    /// </exception>
    public string? AppId
    {
        get;
        init
        {
            if (value is not null && (value.Length == 0 || value[0] == '.' || value[^1] == '.' || value.AsSpan().ContainsAnyExcept(s_idCharacters)))
            {
                throw new ArgumentException($"\"{value}\" cannot be the id of an application. It has only letters, digits, dots, hyphens and underscores.", nameof(value));
            }

            field = value;
        }
    }

    /// <summary>Gets the name that a user reads, or <see langword="null"/>.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the version, or <see langword="null"/>.</summary>
    public string? Version { get; init; }

    /// <summary>
    /// Gets the icon of each window without an <see cref="Window.Icon"/> of its own, in the task bar and the Dock, or <see langword="null"/> for the one of the program. Set it when the
    /// program is not yours, such as <c>dotnet</c> for a tool. It should be a square with 256 pixels.
    /// </summary>
    public Bitmap? Icon { get; init; }

    /// <summary>
    /// Gets whether a <see cref="Controls.Component"/> that fails shows this in its place, so that the rest of the window works. By default
    /// <see langword="true"/>. Without it, such an exception is like one of a handler, see <see cref="Application.Failed"/>. A test wants this.
    /// </summary>
    public bool ShowsFailedParts { get; init; } = true;

    /// <summary>Gets the only clock of the application: input, timers, motion and frames use it. By default the one of the system.</summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public TimeProvider TimeProvider
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = TimeProvider.System;

    /// <summary>Gets the main modifier key for shortcuts, and how keys are written. By default those of the system.</summary>
    public KeyboardStyle KeyboardStyle { get; init; } = OperatingSystem.IsMacOS() ? KeyboardStyle.Mac : OperatingSystem.IsLinux() ? KeyboardStyle.Linux : KeyboardStyle.Windows;

    /// <summary>
    /// Gets how numbers, dates and times are written and read. By default as the user has chosen it for the system. The application makes it the
    /// <see cref="CultureInfo.CurrentCulture"/> of the UI thread, so your code writes them in the same way.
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
    } = CultureInfo.CurrentCulture;

    /// <summary>
    /// Gets whether everything in the windows is at its place at once, also what the application gives a <see cref="Motion"/>. A test says it, so that it finds the end after each action.
    /// </summary>
    internal bool IsStill { get; init; }

    /// <summary>Gets the time of a clock since a start that never changes while the program runs.</summary>
    /// <param name="provider">The clock.</param>
    /// <returns>The time.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="provider"/> is <see langword="null"/>.</exception>
    public static TimeSpan GetTime(TimeProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        return provider.GetElapsedTime(0, provider.GetTimestamp());
    }
}
