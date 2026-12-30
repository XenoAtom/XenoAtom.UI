// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A note about what has happened, with a way back.</summary>
internal static class ToastSample
{
    public static Visual Create()
    {
        var takes = new State<int>(3);
        var button = new Button("Remove a take").IsEnabled(() => takes.Value > 0);
        button.Click(() =>
        {
            takes.Value--;
            Toast.Show(
                button,
                "The take is removed",
                new Command("Undo", () => takes.Value++));
        });
        return new HStack(
            button,
            new TextBlock(() => takes.Value == 1 ? "1 take" : $"{takes.Value} takes")).Spacing(8);
    }
}
