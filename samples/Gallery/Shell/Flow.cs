// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace Gallery.Shell;

/// <summary>A panel of a page that puts its visuals beside each other when there is room, and below each other when there is not. The same visuals move, and keep all that they know.</summary>
internal abstract class Flow : Panel
{
    private int _columns;

    /// <summary>Tells the page when the number of columns is another one, so that the person still sees what they were looking at.</summary>
    /// <param name="columns">The number of columns in which the visuals get their places now.</param>
    protected void FlowInto(int columns)
    {
        if (_columns != 0 && _columns != columns)
        {
            for (var visual = Parent; visual is not null; visual = visual.Parent)
            {
                if (visual is PagePlace place)
                {
                    place.KeepInView();
                    break;
                }
            }
        }

        _columns = columns;
    }

    /// <summary>
    /// Gets a width without the noise in its last digits. A panel gets its width once when it measures, and once as the distance of two edges. With a scale of 1.25 or 1.5 both can
    /// differ a little, and the panel would find another number of columns for the same width.
    /// </summary>
    /// <param name="width">The width.</param>
    protected static double Clean(double width) => Math.Round(width, 6);
}
