// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Desk;
using Gallery.Looks;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;

namespace Gallery.Pages;

/// <summary>Windows with a purpose, each one click away. They open on a desk in the page, or on the screen.</summary>
internal sealed class WindowsPage
{
    private readonly WindowArea _area = new() { Height = 460, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly State<bool> _isOnScreen = new(false);
    private readonly DeskWindows _windows = new();

    // Those that are open, by their names.
    private readonly BindableList<(string Name, Window Window)> _open = [];

    private WindowsPage()
    {
        _area.Content = new Surface(CloseAll);
        Open("Note", DeskWindows.CreateNote);
        Move("Note", 686, 28, 200, 164);
        Open("Letters", DeskWindows.CreateLetters);
        Move("Letters", 384, 206, 504, 236);
        OpenPalette();
        Move("Picture", 20, 20, 400, 290);
        Move("Colors", 446, 20, 212, 200);

        void Move(string name, double left, double top, double width, double height)
            => _area.SetPlace(_open.First(open => open.Name == name).Window, RectF64.FromSize(left, top, width, height));
    }

    public static Visual Create() => new WindowsPage().CreateContent();

    private Visual CreateContent()
    {
        var openers = new WrapStack { Spacing = 8, LineSpacing = 8 };
        Add("Picture", "Its title has a button of the app", Icons.Image, "#2F7DE1", () => Open("Picture", _windows.CreatePicture));
        Add("Colors", "A tool of the picture: it stays above it, and changes its colors", Icons.Palette, "#C2489B", () => OpenPalette());
        Add("Letters", "With a search on its title", Icons.Mail, "#1E8E6A", () => Open("Letters", DeskWindows.CreateLetters));
        Add("Note", "It has no title: drag the paper", Icons.Pin, "#B97A00", () => Open("Note", DeskWindows.CreateNote));
        Add("Player", "It stays above all others", Icons.Play, "#7A55D6", () => Open("Player", DeskWindows.CreatePlayer));
        Add("Question", "The picture waits for the answer, and the others do not", Icons.Help, "#D4522A", () => _ = _windows.AskCopiesAsync(Open("Picture", _windows.CreatePicture)));
        Add("Start", "The picture that an app shows while it starts", Icons.Star, "#0C7F93", () => Open("Start", _windows.CreateStart));

        var tools = new WrapStack { Spacing = 8, LineSpacing = 8 };
        if ((Application.Current.Features & PlatformFeatures.SeveralWindows) != 0)
        {
            tools.Add(new SegmentedControl<bool>(_isOnScreen, static value => value ? "On the screen" : "On this desk", false, true) { Name = "Where the windows are" }.OnChosen(_ => MoveAll()));
        }

        tools.Add(new Button("Side by side").Kind(ButtonKind.Quiet).Click(_area.Tile).IsEnabled(() => _area.Windows.Count > 0));
        tools.Add(new Button("In steps").Kind(ButtonKind.Quiet).Click(_area.Cascade).IsEnabled(() => _area.Windows.Count > 0));
        tools.Add(new Button("Close all").Kind(ButtonKind.Quiet).Click(CloseAll).IsEnabled(() => _open.Count > 0));
        return new VStack(openers, new Plate(_area) { Padding = default, HorizontalAlignment = HorizontalAlignment.Stretch }.Use(DeskPlate.Default), tools) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch };

        void Add(string name, string text, IconData icon, string color, Action open)
            => openers.Add(new Button(new HStack(new Badge(icon, Color.Parse(color)), new TextBlock(name).Kind(TextKind.LabelStrong)) { Spacing = 10 }).Name(name).Tooltip(text).Click(open).Use(OpenerButton.Default));
    }

    private Window OpenPalette()
    {
        var picture = Open("Picture", _windows.CreatePicture);
        return Open("Colors", () => _windows.CreatePalette(picture));
    }

    /// <summary>Opens a window, or brings the one that is open to the front.</summary>
    private Window Open(string name, Func<Window> create)
    {
        foreach (var (other, open) in _open)
        {
            if (other == name)
            {
                open.Activate();
                return open;
            }
        }

        var window = create();

        // The desk and the system each remember its place under this name.
        window.PlacementKey = name;
        _open.Add((name, window));
        window.Closed += (_, _) => _open.Remove((name, window));
        Place(window);
        return window;
    }

    /// <summary>Shows a window where the person wants to have it. One that is open goes there as it is.</summary>
    private void Place(Window window)
    {
        if (_isOnScreen.Value)
        {
            Application.Current.Show(window);
        }
        else
        {
            _area.Show(window);
        }
    }

    private void MoveAll()
    {
        // Those that belong to another one go with it.
        foreach (var (_, window) in _open.ToArray())
        {
            if (window.Owner is null)
            {
                Place(window);
            }
        }
    }

    private void CloseAll()
    {
        foreach (var (_, window) in _open.ToArray())
        {
            window.Close();
        }
    }

    /// <summary>What is behind the windows. Those on the screen close when the page goes.</summary>
    private sealed class Surface(Action left) : Visual
    {
        protected override void OnRender(DrawContext context) => context.Fill(context.Bounds, ThemeColor.Chassis);

        protected override void OnDetached() => left();
    }
}
