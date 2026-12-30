// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Gallery.Shell;

/// <summary>The window: the list of the pages, one page, and the look of the whole app.</summary>
internal static class MainWindow
{
    // In units with texts of 100 %. Below, the panel at the right goes first, then the list. Whoever wants the panel in less room has it in the place of the page.
    private const double RoomForLook = 940;
    private const double RoomForList = 620;

    // Below, the button for the look is only an icon.
    private const double RoomForNames = 360;

    public static Window Create(GalleryOptions options) => Create(options, PageList.All);

    /// <summary>Creates the window with some of the pages.</summary>
    public static Window Create(GalleryOptions options, GalleryPage[] pages)
    {
        var window = new Window("Gallery") { Width = 1180, Height = 780, MinSize = new SizeF64(420, 360), PlacementKey = "main", FrameKind = options.Frame, Background = ThemeColor.Chassis };
        var look = new GalleryLook(Application.Current, window, options);
        var page = new State<GalleryPage>(options.Page is { } name ? PageList.Find(name)! : pages[0]);
        var filter = new State<string>("");

        // What the person has asked for counts more than the room.
        var wantsLook = new State<bool?>(null);
        var hasRoomForLook = new Computed<bool>(() => window.Size.Width >= RoomForLook * look.TextScale);
        var showsLook = new Computed<bool>(() => wantsLook.Value ?? hasRoomForLook.Value);
        var showsList = new Computed<bool>(() => window.Size.Width >= RoomForList * look.TextScale);

        ScrollViewer? body = null;
        var search = CreateSearch(pages, filter, Open);
        var shelf = new Shelf(pages, look, Open);
        var toggleLook = new Command("Look", () => wantsLook.Value = !showsLook.Value) { Icon = Icons.Palette, Gesture = KeyGesture.Primary(Key.L), CheckedWhen = () => showsLook.Value };
        var find = new Command("Find a page", () => search.Focus()) { Gesture = KeyGesture.Primary(Key.F), CanExecute = () => showsList.Value };
        window.Commands.Add(toggleLook);
        window.Commands.Add(find);

        body = new ScrollViewer(new ComputedVisual(() => PageView.Create(page.Value, shelf))) { HorizontalAlignment = HorizontalAlignment.Stretch }
            .IsVisible(() => hasRoomForLook.Value || !showsLook.Value);
        var lookInstead = new If(() => showsLook.Value && !hasRoomForLook.Value, () => new ScrollViewer(LookPanel.Create(look)));
        window.TitleBar = new TitleBar { Icon = new Icon(Icons.Grid), Content = CreateLookButton(window, look, toggleLook) };
        window.Content = new DockLayout()
            .Left(new If(() => showsList.Value, () => new Plate(CreateList(pages, page, filter, search, Open)) { IsQuiet = true, Padding = default, VerticalAlignment = VerticalAlignment.Stretch, Margin = new InsetsF64(0, 0, 3, 0) }.Width(() => 208 * look.TextScale)) { KeepsContent = true })
            .Right(new If(() => showsLook.Value && hasRoomForLook.Value, () => new Plate(new ScrollViewer(LookPanel.Create(look))) { IsQuiet = true, Padding = default, VerticalAlignment = VerticalAlignment.Stretch, Margin = new InsetsF64(3, 0, 0, 0) }.Width(() => 276 * look.TextScale)))
            .Center(new Plate(new DockLayout().Top(CreateBar(window, look, pages, page, showsList, Open)).Center(new ZStack(body, lookInstead)).HorizontalAlignment(HorizontalAlignment.Stretch)) { Padding = default, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch })
            .Padding(3).VerticalAlignment(VerticalAlignment.Stretch).HorizontalAlignment(HorizontalAlignment.Stretch);
        return window;

        void Open(GalleryPage next)
        {
            page.Value = next;
            body!.Offset = default;
            if (!hasRoomForLook.Value)
            {
                // The look would hide the page.
                wantsLook.Value = null;
            }
        }
    }

    private static TextBox CreateSearch(GalleryPage[] pages, State<string> filter, Action<GalleryPage> open)
    {
        var search = new TextBox { Name = "Find a page", Placeholder = "Find a page", Prefix = new Icon(Icons.Search), IsClearable = true, HorizontalAlignment = HorizontalAlignment.Stretch }.Text(filter);

        // Enter opens the first page that is left.
        search.Committed += (_, _) =>
        {
            if (filter.Value.Length > 0 && Array.Find(pages, other => Matches(other, filter.Value)) is { } first)
            {
                open(first);
            }
        };
        return search;
    }

    private static Visual CreateList(GalleryPage[] pages, State<GalleryPage> page, State<string> filter, TextBox search, Action<GalleryPage> open)
    {
        var rows = CreateRows(pages, page, filter, open);
        rows.Add(new TextBlock("No page has this name").Color(ThemeColor.InkFaint).Margin(8).IsVisible(() => !Array.Exists(pages, other => Matches(other, filter.Value))));
        return new DockLayout()
            .Top(new VStack(search) { Padding = new InsetsF64(8, 8, 8, 4), HorizontalAlignment = HorizontalAlignment.Stretch })
            .Center(new ScrollViewer(rows))
            .HorizontalAlignment(HorizontalAlignment.Stretch);
    }

    private static VStack CreateRows(GalleryPage[] pages, State<GalleryPage> page, State<string> filter, Action<GalleryPage> open)
    {
        var rows = new VStack { Padding = new InsetsF64(8, 0, 8, 8), HorizontalAlignment = HorizontalAlignment.Stretch }.FocusScope(FocusScope.Group);
        foreach (var group in pages.GroupBy(static item => item.Group))
        {
            rows.Add(new TextBlock(group.Key).Kind(TextKind.Overline).Color(ThemeColor.InkFaint).Margin(new InsetsF64(8, 14, 8, 6)).IsVisible(() => group.Any(item => Matches(item, filter.Value))));
            foreach (var item in group)
            {
                rows.Add(new Button(new HStack(new Icon(item.Icon), new TextBlock(item.Name)).Spacing(8))
                    .IsChecked(() => page.Value == item)
                    .Click(() => open(item))
                    .IsVisible(() => Matches(item, filter.Value))
                    .HorizontalAlignment(HorizontalAlignment.Stretch)
                    .Use(PlaceButton.Default));
            }
        }

        return rows;
    }

    /// <summary>Creates the button in the title of the window that shows the panel for the look. It is one button in both forms, so it keeps the keyboard when the window gets narrower.</summary>
    private static Button CreateLookButton(Window window, GalleryLook look, Command toggleLook)
    {
        var isNarrow = new Computed<bool>(() => window.Size.Width < RoomForNames * look.TextScale);
        var button = Button.IconOnly(toggleLook).Kind(ButtonKind.Quiet);
        button.Content = new HStack(new Icon(Icons.Palette), new TextBlock(() => toggleLook.Text).IsVisible(() => !isNarrow.Value)) { Spacing = 6 };
        return button;
    }

    /// <summary>Creates the line above the page: its group, or in a narrow window the list as a popup.</summary>
    private static Visual CreateBar(Window window, GalleryLook look, GalleryPage[] pages, State<GalleryPage> page, Computed<bool> showsList, Action<GalleryPage> open)
    {
        return new DockLayout()
            .Center(new ZStack(
                new TextBlock(() => page.Value.Group) { VerticalAlignment = VerticalAlignment.Center }.Kind(TextKind.Overline).Color(ThemeColor.InkFaint).IsVisible(() => showsList.Value),
                new If(() => !showsList.Value, () =>
                {
                    var button = new Button(new HStack(new Icon(Icons.Menu), new TextBlock(() => page.Value.Name) { Wrapping = TextWrapping.NoWrap }).Spacing(8)).Kind(ButtonKind.Quiet);
                    Popup? popup = null;

                    // Beside the list are the padding of the popup, and in a low window its scroll bar.
                    popup = new Popup(new ScrollViewer(CreateRows(pages, page, new State<string>(""), next =>
                    {
                        popup!.Close();
                        open(next);
                    })) { MaxHeight = 420 }.Width(() => Math.Min(208 * look.TextScale, window.Size.Width - 36)));
                    return button.Click(() => popup.Open(button));
                })))
            .Padding(new InsetsF64(16, 8, 8, 0)).HorizontalAlignment(HorizontalAlignment.Stretch);
    }

    private static bool Matches(GalleryPage page, string filter)
        => page.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) || page.Group.Contains(filter, StringComparison.OrdinalIgnoreCase);
}
