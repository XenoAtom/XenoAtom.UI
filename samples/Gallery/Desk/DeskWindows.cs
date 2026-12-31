// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace Gallery.Desk;

/// <summary>Creates each window of the page. None of them knows whether it stands on the screen or in an area.</summary>
internal sealed class DeskWindows
{
    private readonly State<Mood> _mood = new(Mood.All[0]);
    private readonly State<double> _sun = new(.35);

    public Window CreatePicture()
    {
        var window = new Window("Hills") { Width = 400, Height = 290, MinWidth = 220, MinHeight = 160 };
        var print = new Button("Print…");
        var status = new State<string>("");
        print.Clicked += async (_, _) =>
        {
            if (await AskCopiesAsync(window) is { } copies)
            {
                status.Value = copies == 1 ? "1 copy is on its way" : $"{copies} copies are on their way";
            }
        };
        window.TitleBar = new TitleBar { Content = print.Kind(ButtonKind.Quiet) }.Subtitle(() => status.Value.Length > 0 ? status.Value : _mood.Value.Name);
        window.Content = CreateLandscape();
        return window;
    }

    /// <summary>Creates a tool. It belongs to the picture: it stays above it, and closes with it.</summary>
    public Window CreatePalette(Window picture)
    {
        var moods = new Grid { ColumnSpacing = 2, RowSpacing = 2 };
        foreach (var (index, mood) in Mood.All.Index())
        {
            var preview = new Landscape(() => mood, static () => .5) { Width = 56, Height = 36, ClipToBounds = true };
            moods.Cell(index / 3, index % 3, new Button(new VStack(preview, new TextBlock(mood.Name)).Spacing(3))
                .Name(mood.Name)
                .IsChecked(() => _mood.Value == mood)
                .Click(() => _mood.Value = mood)
                .Use(PictureButton.Default));
        }

        return new Window("Colors")
        {
            Owner = picture,
            IsTool = true,
            SizeToContent = true,
            Content = new VStack(
                moods.FocusScope(FocusScope.Group),
                new HStack(new TextBlock("Sun").Color(ThemeColor.InkSoft), new Slider(_sun) { Name = "Height of the sun" }.Grow(1)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch }) { Spacing = 8, Padding = new InsetsF64(8) },
        };
    }

    /// <summary>Asks for a number, and waits for it.</summary>
    /// <returns>The number, or <see langword="null"/> when the person has closed the window.</returns>
    public async Task<int?> AskCopiesAsync(Window owner)
    {
        int? answer = null;
        var copies = new State<int>(1);
        var window = new Window("Print") { Owner = owner, IsModal = true, SizeToContent = true };
        window.Content = new VStack(
            new HStack(
                new Landscape(() => _mood.Value, () => _sun.Value) { Width = 84, Height = 54, ClipToBounds = true },
                new VStack(new TextBlock("How many copies?").Kind(TextKind.Heading), new NumberBox<int>(copies) { Name = "Copies", Minimum = 1, Maximum = 99, Width = 110 }).Spacing(8)) { Spacing = 14 },
            new HStack(
                new Button("Cancel").Click(window.Close),
                new Button("Print").Primary().Click(() =>
                {
                    answer = copies.Value;
                    window.Close();
                })) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.End }) { Spacing = 16, Padding = new InsetsF64(16) };
        await Application.Current.ShowAsync(window);
        return answer;
    }

    /// <summary>Creates a note: no title and no edge, and a drag of the paper moves it.</summary>
    public static Window CreateNote()
    {
        var window = new Window("Note") { SizeToContent = true, FrameKind = WindowFrameKind.None, TitleBar = null, IsMovedByContent = true };
        window.Content = new Plate(new VStack(
            new HStack(
                new TextBlock("Saturday").Kind(TextKind.Heading).Grow(1),
                new Button(new Icon(Icons.Close)) { Name = "Close the note" }.Kind(ButtonKind.Quiet).Click(window.Close)) { HorizontalAlignment = HorizontalAlignment.Stretch },
            new CheckBox("Call the frame maker") { IsOn = true },
            new CheckBox("Print the hills"),
            new CheckBox("Buy tea for Mika")) { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch })
        {
            Padding = new InsetsF64(14, 12, 14, 12),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        }.Use(NotePaper.Default).Use(Theme.Aubade with { TextScale = Application.Current.Theme.TextScale, Density = Application.Current.Theme.Density });
        return window;
    }

    /// <summary>Creates a small player that stays above the other windows.</summary>
    public static Window CreatePlayer()
    {
        var isPlaying = new State<bool>(true);
        var place = new State<double>(.4);
        var window = new Window("Player") { Width = 300, Height = 76, FrameKind = WindowFrameKind.Content, TitleBar = null, IsAlwaysOnTop = true, IsMovedByContent = true, CanResize = false };
        var play = new Button(new Icon().Data(() => isPlaying.Value ? Icons.Pause : Icons.Play)) { Name = "Play" }.Primary().Click(() => isPlaying.Value = !isPlaying.Value);
        window.Content = new HStack(
            play.VerticalAlignment(VerticalAlignment.Center),
            new VStack(
                new TextBlock("Low tide").Kind(TextKind.LabelStrong),
                new TextBlock("Mika and the Lamps").Kind(TextKind.Caption).Color(ThemeColor.InkSoft),
                new Slider(place) { Name = "Place in the song" }.HorizontalAlignment(HorizontalAlignment.Stretch)) { HorizontalAlignment = HorizontalAlignment.Stretch }.Grow(1),
            new Button(new Icon(Icons.Close)) { Name = "Close the player" }.Kind(ButtonKind.Quiet).Click(window.Close)) { Spacing = 10, Padding = new InsetsF64(12, 6, 6, 6) };
        return window;
    }

    /// <summary>Creates a window with a search on its own title.</summary>
    public static Window CreateLetters()
    {
        (string From, string Subject, string Text)[] letters =
        [
            ("Mika", "The frames are here", "The oak ones look best with Dusk. Shall I bring them on Saturday?"),
            ("Harbor Gallery", "Your pictures in May", "We have the long wall for you, from the 4th to the 30th. Please send us six titles."),
            ("Aunt Rosa", "Photos of the garden", "The pear tree is in bloom. I have never seen so many bees."),
            ("Print shop", "Order 2291 is ready", "Twelve sheets on cotton paper. We are open until seven."),
            ("Jonas", "Walk on Sunday?", "The path over the hills is open again. Bring good shoes."),
        ];
        var chosen = new State<int>(0);
        var search = new SearchBox { Name = "Search letters", Width = 170 };
        var numbers = new BindableList<int>(Enumerable.Range(0, letters.Length));
        var selection = new ItemSelection<int>();
        var list = new ListView<int, int>(numbers, static number => number, number => new VStack(
            new TextBlock(() => letters[number.Value].From).Kind(TextKind.LabelStrong),
            new TextBlock(() => letters[number.Value].Subject) { Trimming = TextTrimming.End, Wrapping = TextWrapping.NoWrap }.Kind(TextKind.Caption).Color(ThemeColor.InkSoft)) { Padding = new InsetsF64(0, 5) })
        {
            Name = "Letters",
            ItemText = number => letters[number].From,
            Selection = selection,
            EmptyContent = static () => new TextBlock("No letter has this").Color(ThemeColor.InkSoft),
        }.Filter(() =>
        {
            var term = search.Term;
            return number => $"{letters[number].From} {letters[number].Subject} {letters[number].Text}".Contains(term, StringComparison.CurrentCultureIgnoreCase);
        });
        list.OnSelectionChanged(_ => chosen.Value = letters.Index().Select(static letter => letter.Index).FirstOrDefault(selection.Contains, chosen.Value));
        search.ResultCount(() => list.ItemCount).TotalCount(() => numbers.Count).Results = list;
        return new Window("Letters")
        {
            Width = 520,
            Height = 300,
            MinWidth = 300,
            MinHeight = 180,
            TitleBar = new TitleBar { Icon = new Icon(Icons.Mail), Subtitle = "5 new", Content = search },
            Content = new Splitter(
                list,
                new VStack(
                    new TextBlock(() => letters[chosen.Value].Subject).Kind(TextKind.Title),
                    new TextBlock(() => $"From {letters[chosen.Value].From}").Color(ThemeColor.InkSoft),
                    new TextBlock(() => letters[chosen.Value].Text).IsSelectable(true)) { Spacing = 8, Padding = new InsetsF64(16) }) { Share = .4 },
        };
    }

    /// <summary>Creates the picture that an app shows while it starts. A click closes it.</summary>
    public Window CreateStart()
    {
        var window = new Window("Hills 4") { Width = 380, Height = 230, FrameKind = WindowFrameKind.None, TitleBar = null, IsMovedByContent = true, CanResize = false };
        window.Content = new ZStack(
            CreateLandscape(),
            new VStack(
                new TextBlock("Hills 4").Kind(TextKind.Display).Color((ThemeColor)Colors.White),
                new TextBlock("Pictures from far away").Color((ThemeColor)Colors.White),
                new Button("Begin").Primary().Click(window.Close).Margin(new InsetsF64(0, 12, 0, 0))) { Padding = new InsetsF64(24) });
        return window;
    }

    private Landscape CreateLandscape()
        => new(() => _mood.Value, () => _sun.Value) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, ClipToBounds = true };
}
