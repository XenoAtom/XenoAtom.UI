// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Sheets.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Sheets.Views;

/// <summary>What the window asks before it does something.</summary>
internal static class SheetDialogs
{
    /// <summary>Asks for the name of a sheet.</summary>
    /// <param name="owner">What the dialog belongs to.</param>
    /// <param name="sheet">The sheet.</param>
    /// <returns>The new name, or <see langword="null"/>.</returns>
    public static async Task<string?> AskNameAsync(Visual owner, Sheet sheet)
    {
        var text = new State<string>(sheet.Name);
        var field = new TextBox { Name = "Name", HorizontalAlignment = HorizontalAlignment.Stretch }.Text(text);
        var error = new Computed<string?>(() => sheet.Book.CheckName(text.Value, sheet));
        var content = new VStack(
            field,
            new TextBlock(() => error.Value ?? "All formulas that read this sheet get the new name too.") { Kind = TextKind.BodySmall, Wrapping = TextWrapping.Wrap }.Color(() => error.Value is null ? ThemeColor.InkSoft : ThemeColor.FaultInk))
        { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch }.MinWidth(() => 340 * Application.Current.Theme.TextScale);
        var rename = new DialogButton("Rename") { IsMain = true, CanChoose = () => error.Value is null };
        return await new Dialog("Rename the sheet", content, rename, DialogButton.Cancel).ShowAsync(owner) == rename ? text.Peek().Trim() : null;
    }

    /// <summary>Asks how a CSV file is written.</summary>
    /// <param name="owner">What the dialog belongs to.</param>
    /// <returns>The answer, or <see langword="null"/>.</returns>
    public static async Task<CsvLook?> AskCsvAsync(Visual owner)
    {
        // Where a comma is in the numbers, programs expect something else between the cells.
        var separator = new State<char>(CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator == "," ? ';' : ',');
        var isAsShown = new State<bool>(false);
        var content = new VStack(
            new TextBlock("Between the cells") { Kind = TextKind.Label },
            new SegmentedControl<char>(separator, static one => one switch { ',' => "Comma", ';' => "Semicolon", _ => "Tab" }, ',', ';', '\t') { Name = "Between the cells" },
            new CheckBox("Numbers as the sheet shows them", "Such as \u20ac1,200.00. Otherwise they have all their decimals, and other programs can calculate with them.") { Margin = new InsetsF64(0, 8, 0, 0) }.IsOn(isAsShown),
            new TextBlock("The file has the values of this sheet. Formulas, colors and the other sheets are not in it.") { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft, Wrapping = TextWrapping.Wrap, Margin = new InsetsF64(0, 8, 0, 0) })
        { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Stretch }.MinWidth(() => 380 * Application.Current.Theme.TextScale);
        var save = new DialogButton("Choose the file") { IsMain = true };
        return await new Dialog("Save as CSV", content, save, DialogButton.Cancel).ShowAsync(owner) == save ? new CsvLook(separator.Peek(), isAsShown.Peek()) : null;
    }
}
