// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Views;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace Settings.Shell;

/// <summary>The window of the app: the title with undo and redo, and the view. Its own look is one of its settings.</summary>
public static class SettingsWindow
{
    private static readonly Dictionary<string, IconData> s_icons = new(StringComparer.Ordinal)
    {
        ["look"] = Icons.Palette,
        ["gallery"] = Icons.Image,
        ["practice.machine"] = Icons.Laptop,
        ["practice.network"] = Icons.Network,
        ["practice.display"] = Icons.Display,
        ["practice.backup"] = Icons.Archive,
    };

    /// <summary>Gets the names of the pages, such as <c>practice.network</c>.</summary>
    public static string[] Pages => [.. s_icons.Keys];

    /// <summary>Creates the window. It reads the settings by itself.</summary>
    /// <param name="source">Where the settings come from.</param>
    /// <param name="look">How the window looks until the group <c>look</c> is read.</param>
    /// <param name="firstGroup">The page of <see cref="Pages"/> that is shown first, or <see langword="null"/>.</param>
    /// <returns>The window.</returns>
    public static Window Create(ISettingsSource source, SettingsLook look, string? firstGroup) => Create(source, look, firstGroup, out _);

    internal static Window Create(ISettingsSource source, SettingsLook look, string? firstGroup, out SettingsView settings)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(look);
        var application = Application.Current;
        var session = new SettingsSession(source, look.Words, application.TimeProvider);
        var view = settings = new SettingsView(session, new SettingsViewOptions
        {
            FirstGroup = firstGroup,
            Icons = s_icons,
            Pages = new Dictionary<string, Func<GroupEditor, SettingsPage>> { ["gallery"] = static group => new GalleryPage(group) },
        });
        var window = new Window("Settings") { Width = 900, Height = 640, MinWidth = 340, MinHeight = 320, PlacementKey = "main", Background = ThemeColor.Chassis }.Title(() => session.Words.AppTitle);
        window.Commands.Add(view.SaveCommand);
        window.Commands.Add(view.UndoCommand);
        window.Commands.Add(view.RedoCommand);
        window.Commands.Add(view.FindCommand);
        window.TitleBar = new TitleBar
        {
            Icon = new Icon(Icons.Settings),
            Content = new HStack(Button.IconOnly(view.UndoCommand).Kind(ButtonKind.Quiet), Button.IconOnly(view.RedoCommand).Kind(ButtonKind.Quiet)) { HorizontalAlignment = HorizontalAlignment.End },
        };
        window.Content = view.Margin(new InsetsF64(3, 0, 3, 3));
        look.Apply(application, window);
        session.StateChanged += group =>
        {
            if (group.Name == SettingsLook.Group && group.State is { } state)
            {
                look = SettingsLook.Read(state) with { Fonts = look.Fonts };
                session.Words = look.Words;
                look.Apply(application, window);
            }
        };
        window.Closing += async e => e.IsCanceled = !await view.CanCloseAsync();
        _ = view.LoadAsync();
        return window;
    }
}
