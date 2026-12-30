// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Mcp;

/// <summary>How an application runs without a window: nobody needs a display, a GPU or a window system, and its frames stay in memory.</summary>
/// <remarks>The application changes nothing for this. It only has to start its <see cref="McpEndpoint"/>, and to run with .NET and not as a native program.</remarks>
public sealed record OfflineOptions
{
    /// <summary>The largest <see cref="Width"/> and <see cref="Height"/>.</summary>
    public const double MaxSize = 10_000;

    /// <summary>The largest <see cref="Scale"/>.</summary>
    public const double MaxScale = 8;

    /// <summary>Gets the width of the first window, or <see langword="null"/> for the one that the application asks for.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not from 1 to <see cref="MaxSize"/>.</exception>
    public double? Width
    {
        get;
        init => field = Verify(value, 1, MaxSize, nameof(Width));
    }

    /// <summary>Gets the height of the first window, or <see langword="null"/> for the one that the application asks for.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not from 1 to <see cref="MaxSize"/>.</exception>
    public double? Height
    {
        get;
        init => field = Verify(value, 1, MaxSize, nameof(Height));
    }

    /// <summary>Gets the pixels of the display in one unit. By default 1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not from 0.25 to <see cref="MaxScale"/>.</exception>
    public double Scale
    {
        get;
        init => field = Verify(value, .25, MaxScale, nameof(Scale))!.Value;
    } = 1;

    /// <summary>Gets whether the user has chosen dark colors for all applications, or <see langword="null"/> when the system does not say. An application with a theme of its own keeps it.</summary>
    public bool? IsDark { get; init; }

    /// <summary>Gets whether the user has chosen strong contrasts for all applications.</summary>
    public bool IsHighContrast { get; init; }

    /// <summary>Writes the options for the environment of a process.</summary>
    internal string Write() => string.Create(CultureInfo.InvariantCulture, $"{Width};{Height};{Scale};{IsDark};{IsHighContrast}");

    /// <summary>Reads what <see cref="Write"/> has written. It comes from the tool of the same version or from an older one, so what is not understood is left out.</summary>
    internal static OfflineOptions Read(string? text)
    {
        var parts = (text ?? "").Split(';');
        try
        {
            return new OfflineOptions
            {
                Width = GetNumber(0),
                Height = GetNumber(1),
                Scale = GetNumber(2) ?? 1,
                IsDark = GetFlag(3),
                IsHighContrast = GetFlag(4) == true,
            };
        }
        catch (ArgumentOutOfRangeException)
        {
            return new OfflineOptions();
        }

        double? GetNumber(int index) => index < parts.Length && double.TryParse(parts[index], NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;

        bool? GetFlag(int index) => index < parts.Length && bool.TryParse(parts[index], out var flag) ? flag : null;
    }

    private static double? Verify(double? value, double least, double most, string name)
        => value is null || (value >= least && value <= most)
            ? value
            : throw new ArgumentOutOfRangeException(name, value, string.Create(CultureInfo.InvariantCulture, $"It is from {least} to {most}."));
}
