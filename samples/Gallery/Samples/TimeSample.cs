// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A time in the hours of an office, in steps of a quarter of an hour.</summary>
internal static class TimeSample
{
    public static Visual Create()
    {
        var start = new State<TimeOnly>(new TimeOnly(9, 30));
        return new Field("Meeting", new TimePicker(start)
        {
            Minimum = new TimeOnly(8, 0),
            Maximum = new TimeOnly(18, 0),
            Step = TimeSpan.FromMinutes(15),
        }).Help(() => $"It ends at {start.Value.AddHours(1):t}.");
    }
}
