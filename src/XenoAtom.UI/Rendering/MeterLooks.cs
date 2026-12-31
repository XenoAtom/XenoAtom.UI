// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Looks for a <see cref="Meter"/>. A program contains only those that it names.</summary>
/// <remarks>
/// <code>
/// var meter = new Meter { Look = MeterLooks.Battery };   // This one
/// Application.Current.Use(MeterLooks.Solid);             // All of them
/// </code>
/// Each one can have <see cref="LevelControl.Colors"/> and limits. All but <see cref="Battery"/> and <see cref="Signal"/> also show a target and a highest value.
/// </remarks>
public static class MeterLooks
{
    /// <summary>Gets the thin marks of Timbre, as on a mixing desk. The light ends exactly at the value.</summary>
    public static TimbreMeter Marks => TimbreMeter.Default;

    /// <summary>Gets a bar with round ends.</summary>
    public static MeterLook Solid => field ??= new();

    /// <summary>Gets a thin line for a row of a list.</summary>
    public static MeterLook Line => field ??= new() { Breadth = 4 };

    /// <summary>Gets a row of blocks.</summary>
    public static SegmentMeterLook Blocks => field ??= new();

    /// <summary>Gets a row of dots.</summary>
    public static SegmentMeterLook Dots => field ??= new() { Breadth = 8, Length = 8, Space = 5, Radius = 4 };

    /// <summary>Gets marks that lean as the logo of Timbre does.</summary>
    public static SegmentMeterLook Leaning => field ??= new() { Breadth = 10, Length = 4, Space = 3, Leans = true };

    /// <summary>Gets a thin line with all of its colors, and a marker at the value.</summary>
    public static MarkerMeterLook Marker => field ??= new();

    /// <summary>Gets the <see cref="Meter.Parts"/> one after the other, with their names.</summary>
    public static PartMeterLook Parts => field ??= new();

    /// <summary>Gets a battery.</summary>
    public static BatteryMeterLook Battery => field ??= new();

    /// <summary>Gets four bars that rise.</summary>
    public static SignalMeterLook Signal => field ??= new();

    /// <summary>Gets the level of a channel of sound, with a lamp for clipping.</summary>
    public static ChannelMeterLook Channel => field ??= new();
}
