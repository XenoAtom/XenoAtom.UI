// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Looks;

/// <summary>One window with several looks. What it shows names no color and no shape, so each look changes all of it.</summary>
internal static class MainWindow
{
    public static Window Create()
    {
        var takes = new State<int>(0);
        var isLocked = new State<bool>(false);
        return new Window("Looks")
        {
            Width = 560,
            Height = 244,

            // The window shows only in the seams between the plates.
            Background = ThemeColor.Chassis,
            Content = new VStack(
                new Plate(
                    new HStack(
                        Look("Nocturne", Theme.Nocturne, Skin.Default),
                        Look("Aubade", Theme.Aubade, Skin.Default),
                        Look("Green", Theme.Nocturne.WithAccent(Color.FromOklch(.74, .15, 152)), Skin.Default),
                        Look("Marcato", Theme.Marcato, Skin.Default),
                        Look("Draft", Theme.Nocturne, new DraftSkin()),
                        Look("Draft, light", Theme.Aubade, new DraftSkin())).Spacing(8)).IsQuiet(true).Padding(12),
                new Plate(
                    new VStack(
                        new TextBlock("Recorder").Kind(TextKind.Title),
                        new TextBlock(() => takes.Value == 1 ? "1 take" : $"{takes.Value} takes"),
                        new HStack(
                            new Button("Record").Primary().Click(() => takes.Value++).IsEnabled(() => !isLocked.Value),
                            new Button("Clear").Click(() => takes.Value = 0).IsEnabled(() => !isLocked.Value && takes.Value > 0),
                            new Button("Lock").Kind(ButtonKind.Quiet).Click(() => isLocked.Value = !isLocked.Value)).Spacing(8)).Spacing(12)).Padding(16),
                new HStack(
                    // Another renderer for the buttons in this plate, with every look.
                    new Plate(new HStack(new Button("Inbox"), new Button("Archive")).Spacing(8)).Padding(12).Use(RailButton.Default),

                    // Another theme for one part of the window.
                    new Plate(new Button("Always light")).Padding(12).Use(Theme.Aubade)).Spacing(3)).Spacing(3).Padding(3).HorizontalAlignment(HorizontalAlignment.Stretch),
        };
    }

    private static Button Look(string name, Theme theme, Skin skin) => new Button(name).Click(() =>
    {
        Application.Current.Use(theme);
        Application.Current.Use(skin);
    });
}
