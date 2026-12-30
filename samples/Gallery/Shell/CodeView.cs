// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Gallery.Shell;

/// <summary>The text of a sample, with a button that copies it.</summary>
internal static class CodeView
{
    public static Visual Create(string file)
    {
        var code = SampleText.Read(file);
        Button? button = null;
        button = Button.IconOnly(new Command("Copy the code", async () =>
        {
            if (Application.Current.Clipboard is not { } clipboard)
            {
                return;
            }

            try
            {
                await clipboard.SetTextAsync(code);
                Toast.Show(button!, "The code is in the clipboard");
            }
            catch (InvalidOperationException)
            {
                Toast.Show(button!, "Another app holds the clipboard. Copy again");
            }
        }) { Icon = Icons.Copy }).Kind(ButtonKind.Quiet).HorizontalAlignment(HorizontalAlignment.End).VerticalAlignment(VerticalAlignment.Top).Margin(6);

        var text = new TextBlock(code) { Kind = TextKind.Code, Spans = CodeColors.Find(code), IsSelectable = true, Wrapping = TextWrapping.NoWrap, Margin = new InsetsF64(16, 14, 48, 14) };

        // Code goes from left to right in each language.
        return new Plate(new ZStack(
            new ScrollViewer(text) { Directions = ScrollDirections.Horizontal, HorizontalAlignment = HorizontalAlignment.Stretch }.FlowDirection(FlowDirection.LeftToRight),
            button).HorizontalAlignment(HorizontalAlignment.Stretch)) { Padding = default }.HorizontalAlignment(HorizontalAlignment.Stretch).Use(CodePlate.Default);
    }
}
