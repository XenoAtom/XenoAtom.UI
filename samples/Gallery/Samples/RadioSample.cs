// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

internal static class RadioSample
{
    private enum Update
    {
        AtNight,
        Ask,
        Never,
    }

    public static Visual Create()
    {
        var update = new State<Update>(Update.Ask);
        return new RadioGroup<Update>(
            update,
            new RadioButton<Update>(Update.AtNight, "Install at night", "When nobody uses the computer"),
            new RadioButton<Update>(Update.Ask, "Ask me", "A message, never in the middle of work"),
            new RadioButton<Update>(Update.Never, "Never")) { Spacing = 8, Name = "Updates" };
    }
}
