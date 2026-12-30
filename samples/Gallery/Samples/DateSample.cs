// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Two days, of which the second one is never before the first one.</summary>
internal static class DateSample
{
    public static Visual Create()
    {
        var first = new State<DateOnly>(new DateOnly(2027, 1, 7));
        var last = new State<DateOnly?>(null);
        return new Form(
            new Field("From", new DatePicker(first)),
            new Field("Until", new DatePicker(last) { IsOptional = true }.Minimum(() => first.Value))
                .Help(() => last.Value is { } day ? $"{day.DayNumber - first.Value.DayNumber + 1} days" : "Without an end"));
    }
}
