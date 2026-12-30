// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace SystemApp.Model;

/// <summary>Numbers as somebody reads them.</summary>
public static class Units
{
    /// <summary>What stands in the place of a value that is not known.</summary>
    public const string Nothing = "–";

    /// <summary>Gets bytes with the unit that fits.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The number and its unit.</returns>
    public static (string Value, string Unit) GetSize(long bytes)
    {
        var (value, unit) = (double)bytes switch
        {
            >= 1L << 40 => (bytes / (double)(1L << 40), "TiB"),
            >= 1L << 30 => (bytes / (double)(1L << 30), "GiB"),
            _ => (bytes / (double)(1L << 20), "MiB"),
        };
        return (value.ToString(value < 100 ? "0.0" : "0", CultureInfo.CurrentCulture), unit);
    }

    /// <summary>Gets bytes as one text.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The text.</returns>
    public static string GetText(long bytes)
    {
        var (value, unit) = GetSize(bytes);
        return $"{value} {unit}";
    }

    /// <summary>Gets bytes for a place where the unit is always GiB.</summary>
    /// <param name="bytes">The bytes, or <see langword="null"/> when nobody knows them.</param>
    /// <returns>The number without its unit.</returns>
    public static string GetGibibytes(long? bytes) => bytes is { } known ? (known / (double)(1L << 30)).ToString("0.0", CultureInfo.CurrentCulture) : Nothing;

    /// <summary>Gets a load as a number.</summary>
    /// <param name="load">The load from 0 to 100, or <see cref="double.NaN"/>.</param>
    /// <returns>The text without a unit.</returns>
    public static string GetLoad(double load) => double.IsNaN(load) ? Nothing : load.ToString("0.0", CultureInfo.CurrentCulture);

    /// <summary>Gets a time with its two largest units.</summary>
    /// <param name="time">The time.</param>
    /// <returns>The text.</returns>
    public static string GetTime(TimeSpan time) => time switch
    {
        { TotalDays: >= 1 } => string.Create(CultureInfo.InvariantCulture, $"{time.Days} d {time.Hours:00} h"),
        { TotalHours: >= 1 } => string.Create(CultureInfo.InvariantCulture, $"{time.Hours} h {time.Minutes:00} min"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{time.Minutes} min"),
    };
}
