// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Gallery.Samples;

/// <summary>The commands of an editor in two groups.</summary>
internal static class ToolBarSample
{
    public static Visual Create()
    {
        var steps = new State<int>(0);
        var isBold = new State<bool>(false);
        var write = new Command("Write", () => steps.Value++)
        {
            Icon = Icons.Edit,
            Importance = CommandImportance.High,
        };
        var undo = new Command("Undo", () => steps.Value--)
        {
            Icon = Icons.Undo,
            CanExecute = () => steps.Value > 0,
        };
        var bold = new Command("Bold", () => isBold.Value = !isBold.Value)
        {
            Icon = Icons.Star,
            CheckedWhen = () => isBold.Value,
        };

        return new VStack(
            new Plate(new ToolBar([write, undo], [bold])) { Padding = new InsetsF64(5) },
            new TextBlock(() => $"{steps.Value} steps, {(isBold.Value ? "bold" : "not bold")}")).Spacing(8);
    }
}
