// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI;

/// <summary>
/// Tells a developer, once for each control, that its value is outside of its range, such as 40 in a slider that nobody has given a <c>Maximum</c>. A control asks after it is drawn: then all that
/// the application sets in the same turn is there. A meter and a gauge do not ask, because a level over the limit is what they are for.
/// </summary>
internal struct RangeWarning
{
    private bool _isTold;

    /// <summary>Looks at the value of a control that has been drawn.</summary>
    /// <param name="control">The control.</param>
    /// <param name="value">Its value.</param>
    /// <param name="minimum">The smallest one.</param>
    /// <param name="maximum">The largest one. When it is not larger than the smallest one, nobody knows the range yet.</param>
    /// <param name="advice">What to do, when it is not to set the end of the range.</param>
    public void Check(Control control, double value, double minimum, double maximum, string? advice = null)
    {
        // A player can be a little behind the end of its film, and a sum a little above 1. Nobody sees less than a hundredth.
        var tolerance = (maximum - minimum) / 100;
        if (_isTold || !(maximum > minimum) || !(value < minimum - tolerance || value > maximum + tolerance))
        {
            return;
        }

        _isTold = true;
        advice ??= value > maximum ? "Set Maximum." : "Set Minimum.";
        control.SystemWindow!.Application!.Warn(FormattableString.Invariant($"{control} has the value {value}, and its range goes from {minimum} to {maximum}. So it shows the end of the range. {advice}"));
    }
}
