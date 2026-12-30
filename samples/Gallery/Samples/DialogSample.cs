// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A question before something that cannot be undone.</summary>
internal static class DialogSample
{
    private static readonly DialogButton s_remove = new("Remove") { IsDangerous = true };
    private static readonly DialogButton s_keep = new("Keep") { IsSafe = true };

    public static Visual Create()
    {
        var state = new State<string>("melody.printing is installed");
        var button = new Button("Remove…").Kind(ButtonKind.Danger);
        button.Clicked += async (_, _) =>
        {
            var answer = await Dialog.AskAsync(
                button,
                "Remove melody.printing?",
                "Apps cannot print until you install it again.",
                s_remove,
                s_keep);
            if (answer == s_remove)
            {
                state.Value = "melody.printing is removed";
            }
        };
        return new HStack(button, new TextBlock(() => state.Value)).Spacing(8);
    }
}
