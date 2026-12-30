// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>What shows many items.</summary>
internal static class DataPages
{
    private const string Group = "Data";
    private const string Doc = "doc/lists.md";

    private static readonly string[] s_months = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];

    public static GalleryPage[] All { get; } =
    [
        new("List", Group, Icons.List, "Items from top to bottom, each one in a row with any content. A million of them cost no more than a few.")
        {
            Stage = static () =>
            {
                var list = CreateNumbers(100_000);
                list.Height = 200;
                return new Stage(
                    list,
                    Knob.Choice("SelectionMode", list.Bind.SelectionMode),
                    Knob.Number("RowHeight", list.Bind.RowHeight, 20, 80),
                    Knob.Value("CurrentIndex", () => $"{list.CurrentIndex}"),
                    Knob.Switch("IsEnabled", list.Bind.IsEnabled)) { FillsWidth = true };
            },
            Examples =
            [
                new("Rows of different heights", "A row is as high as its content. The list measures only the rows that it shows.", static () => new ListView<int, int>(
                    new BindableList<int>(Enumerable.Range(1, 1000)),
                    static number => number,
                    static number => new VStack(
                        new TextBlock(() => $"Note {number.Value}"),
                        new TextBlock(() => string.Join(' ', Enumerable.Repeat("and more to say", 1 + (number.Value * 7 % 5)))).Color(ThemeColor.InkSoft)))
                    { Name = "Notes", HorizontalAlignment = HorizontalAlignment.Stretch, Height = 180, ItemText = static number => $"Note {number}" }),
                new("Groups", "The header of the group stays at the top until the next one pushes it away.", static () => new ListView<int, int>(
                    new BindableList<int>(Enumerable.Range(1, 1000)),
                    static number => number,
                    static number => new TextBlock(() => $"Note {number.Value}"))
                    {
                        Name = "Notes in groups",
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Height = 180,
                        ItemText = static number => $"Note {number}",
                        ItemGroup = static number => s_months[(number - 1) / 90],
                        GroupOrder = static (a, b) => Array.IndexOf(s_months, a).CompareTo(Array.IndexOf(s_months, b)),
                    }),
                new("Items of a server", "The list asks for a page when somebody looks at it. Until then its rows are empty.", static () => new ListView<int, int>(
                    new PagedItems<int>(LoadAsync),
                    static number => number,
                    static number => new TextBlock(() => $"Customer {number.Value:N0}"))
                    { Name = "Customers", HorizontalAlignment = HorizontalAlignment.Stretch, Height = 180, ItemText = static number => $"Customer {number:N0}" }),
                new("Nothing there", "It says what is missing, and what to do about it.", static () => new ListView<string, string>(new BindableList<string>(), static text => text, static text => new TextBlock(() => text.Value))
                {
                    Name = "Projects",
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Height = 120,
                    EmptyContent = static () => new VStack(new TextBlock("No projects yet").Color(ThemeColor.InkSoft), new Button("New project")) { Spacing = 8 },
                }),
            ],
            Sample = ("ListSample.cs", ListSample.Create),
            Keys =
            [
                ("Up, Down, Page Up, Page Down, Home, End", "Go to a row"),
                ("Letters", "Go to the next row that begins with them"),
                ("Space", "Selects the row"),
                ("Shift, Ctrl or ⌘ with these", "Select more than one"),
                ("Enter", "Opens the row, when it can be opened"),
            ],
            Doc = Doc,
        },
    ];

    /// <summary>A server that needs half a second for each page after the first one.</summary>
    private static async Task<Page<int>> LoadAsync(PageRequest request, CancellationToken cancellationToken)
    {
        const int total = 100_000;
        if (request.Start > 0)
        {
            await Task.Delay(TimeSpan.FromSeconds(.5), Application.Current.TimeProvider, cancellationToken);
        }

        return new Page<int>([.. Enumerable.Range(request.Start + 1, Math.Clamp(total - request.Start, 0, request.Count))], total);
    }

    private static ListView<int, int> CreateNumbers(int count) => new(
        new BindableList<int>(Enumerable.Range(1, count)),
        static number => number,
        static number => new TextBlock(() => $"{number.Value:N0}"))
    {
        Name = "Numbers",
        RowHeight = 28,
        ItemText = static number => number.ToString(CultureInfo.InvariantCulture),
    };
}
