// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using SystemApp.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace SystemApp.Views;

/// <summary>How a process or a service looks everywhere in the app.</summary>
internal static class EntryLook
{
    public static LampState GetLamp(EntryState state) => state switch
    {
        EntryState.Running => LampState.Ok,
        EntryState.Changing => LampState.Busy,
        EntryState.Failed => LampState.Fault,
        _ => LampState.Off,
    };

    public static string GetState(EntryState state) => state switch
    {
        EntryState.Running => "Running",
        EntryState.Changing => "Starting",
        EntryState.Failed => "Failed",
        _ => "Stopped",
    };

    /// <summary>Since when the computer does not answer.</summary>
    public static string GetLost(SystemSession session) => session.LostSince is { } since ? $"No answer since {since.ToString("T", CultureInfo.CurrentCulture)}" : "";

    /// <summary>A name at the start of a line, and a value at its end.</summary>
    public static Visual CreateLine(string name, Func<string> getValue) => new HStack(
        new TextBlock(name).Color(ThemeColor.InkSoft).Grow(1),
        new TextBlock(() => getValue()).Kind(TextKind.Numeric)) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch };

    /// <summary>The heading above a curve: what it is, and the value of now.</summary>
    public static Visual CreateReading(string name, Func<string> getValue, string unit, string end) => new HStack(
        new TextBlock(name).Kind(TextKind.Overline).Color(ThemeColor.InkSoft),
        new TextBlock(() => getValue()).Kind(TextKind.Title),
        new TextBlock(unit).Color(ThemeColor.InkSoft).Grow(1),
        new TextBlock(end).Kind(TextKind.Overline).Color(ThemeColor.InkFaint)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
}
