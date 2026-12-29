// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI;

/// <summary>Says how wide a column of a <see cref="Controls.Grid"/> is, or how high a row is.</summary>
/// <remarks>The default value is <see cref="Auto"/>.</remarks>
public readonly record struct Track
{
    private readonly double _min;

    // Null is infinite, so that the default value has no limit.
    private readonly double? _max;

    private Track(TrackKind kind, double value) => (Kind, Value) = (kind, value);

    /// <summary>Gets a track that is as large as the largest visual in it.</summary>
    /// <remarks>
    /// With too little room it gives up as much as the visuals in it do: a text gets more lines, a button keeps its size. It gets more than it needs
    /// when a visual in it grows and no <see cref="Share"/> takes the room.
    /// </remarks>
    public static Track Auto => default;

    internal TrackKind Kind { get; }

    /// <summary>Gets the length or the share.</summary>
    internal double Value { get; }

    internal double Minimum => _min;

    internal double Maximum => _max ?? double.PositiveInfinity;

    /// <summary>Creates a track with a length that does not depend on what is in it.</summary>
    /// <param name="length">The length.</param>
    /// <returns>The track.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is negative or not finite.</exception>
    public static Track Fixed(double length)
        => length >= 0 && double.IsFinite(length)
            ? new Track(TrackKind.Fixed, length)
            : throw new ArgumentOutOfRangeException(nameof(length), length, "A length is 0 or a positive number.");

    /// <summary>Creates a track that takes a share of the room that the other tracks leave.</summary>
    /// <param name="share">The share, compared with the other shares: a track with 2 is twice as large as one with 1.</param>
    /// <returns>The track.</returns>
    /// <remarks>
    /// It is never smaller than the smallest size of what is in it, even when the shares are then no longer right. Where nothing limits the room, the
    /// shares are as large as needed to show everything in their natural size.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="share"/> is not a positive finite number.</exception>
    public static Track Share(double share)
        => share > 0 && double.IsFinite(share)
            ? new Track(TrackKind.Share, share)
            : throw new ArgumentOutOfRangeException(nameof(share), share, "A share is a positive number.");

    /// <summary>Gets the same track with a smallest length.</summary>
    /// <param name="length">The length. It wins over the one of <see cref="Max"/>.</param>
    /// <returns>The track.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is negative or not finite.</exception>
    public Track Min(double length)
        => length >= 0 && double.IsFinite(length)
            ? new Track(this, length, _max)
            : throw new ArgumentOutOfRangeException(nameof(length), length, "A length is 0 or a positive number.");

    /// <summary>Gets the same track with a largest length, also when what is in it needs more.</summary>
    /// <param name="length">The length. It can be infinite, which is no limit.</param>
    /// <returns>The track.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is negative or <see cref="double.NaN"/>.</exception>
    public Track Max(double length)
        => length >= 0
            ? new Track(this, _min, double.IsPositiveInfinity(length) ? null : length)
            : throw new ArgumentOutOfRangeException(nameof(length), length, "A length is 0 or a positive number.");

    /// <inheritdoc/>
    public override string ToString()
    {
        var text = Kind switch
        {
            TrackKind.Fixed => string.Create(CultureInfo.InvariantCulture, $"Fixed({Value})"),
            TrackKind.Share => string.Create(CultureInfo.InvariantCulture, $"Share({Value})"),
            _ => "Auto",
        };
        text += _min > 0 ? string.Create(CultureInfo.InvariantCulture, $".Min({_min})") : "";
        return text + (_max is { } max ? string.Create(CultureInfo.InvariantCulture, $".Max({max})") : "");
    }

    private Track(Track track, double min, double? max)
    {
        (Kind, Value) = (track.Kind, track.Value);
        (_min, _max) = (min, max);
    }
}

internal enum TrackKind
{
    Auto,
    Fixed,
    Share,
}
