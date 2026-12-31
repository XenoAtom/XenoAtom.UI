// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Phases;

/// <summary>Finds who shows that a visual has failed. A run asks in its exception filter, so without an answer the exception goes on as it was.</summary>
internal static class FailedParts
{
    /// <summary>Gives an exception to the nearest component around a visual that does not show another one already.</summary>
    /// <param name="visual">The visual whose code has failed.</param>
    /// <param name="exception">The exception.</param>
    /// <returns>Whether a component shows it. It does so in this frame.</returns>
    public static bool TryShow(Visual visual, Exception exception)
    {
        if (visual.SystemWindow?.Application is not { Info.ShowsFailedParts: true })
        {
            return false;
        }

        for (var around = visual; around is not null; around = around.Parent)
        {
            if (around is Component component && component.TryFail(exception))
            {
                return true;
            }
        }

        return false;
    }
}
