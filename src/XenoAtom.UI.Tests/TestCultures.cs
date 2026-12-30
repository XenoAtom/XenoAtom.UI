// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Tests;

/// <summary>
/// Cultures with a calendar that a test names. The calendar that a culture has by itself comes from the system: "ar-SA" has <see cref="UmAlQuraCalendar"/> on macOS,
/// and the Gregorian one on Ubuntu.
/// </summary>
internal static class TestCultures
{
    /// <summary>Gets a culture with one of its calendars, or with its own one.</summary>
    public static CultureInfo Get(string name, Type? calendar = null)
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo(name).Clone();
        if (calendar is not null)
        {
            culture.DateTimeFormat.Calendar = culture.OptionalCalendars.First(each => each.GetType() == calendar);
        }

        return culture;
    }
}
