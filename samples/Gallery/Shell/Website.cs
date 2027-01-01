// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Gallery.Shell;

/// <summary>A page of the website.</summary>
/// <param name="Path">Its place below the website, such as <c>docs/buttons/</c>.</param>
/// <param name="Title">Its title, as a reader sees it there.</param>
internal sealed record WebPage(string Path, string Title)
{
    public Uri Address { get; } = new(Website.Home, Path);
}

/// <summary>The website of XenoAtom.UI. Its address stands only here.</summary>
internal static class Website
{
    public static Uri Home { get; } = new("https://xenoatom.github.io/ui/");

    /// <summary>Gets the page about a control: its picture, its code, its states and its properties.</summary>
    /// <param name="name">The name of the control, such as <c>Combo box</c>.</param>
    public static WebPage GetControl(string name) => new($"controls/{GetSlug(name)}/", name);

    /// <summary>Gets the name of a control in addresses and files, such as <c>combo-box</c>.</summary>
    public static string GetSlug(string name) => name.ToLowerInvariant().Replace(' ', '-');
}

/// <summary>The pages of the guide that a page of the gallery leads to. A test compares them with <c>site/docs</c>.</summary>
internal static class Guide
{
    public static WebPage FirstApp { get; } = new("docs/first-app/", "Your first app");
    public static WebPage Values { get; } = new("docs/values/", "State and data binding");
    public static WebPage Themes { get; } = new("docs/themes/", "Themes and skins");
    public static WebPage Layout { get; } = new("docs/layout/", "Layout");
    public static WebPage Panels { get; } = new("docs/panels/", "Panels");
    public static WebPage Text { get; } = new("docs/text/", "Text");
    public static WebPage Images { get; } = new("docs/images/", "Images and SVG");
    public static WebPage Icons { get; } = new("docs/icons/", "Icons");
    public static WebPage Scrolling { get; } = new("docs/scrolling/", "Scrolling");
    public static WebPage Navigation { get; } = new("docs/navigation/", "Navigation, tabs and bars");
    public static WebPage Docking { get; } = new("docs/docking/", "Docking");
    public static WebPage Windows { get; } = new("docs/windows/", "Windows");
    public static WebPage MoreWindows { get; } = new("docs/more-windows/", "Tool windows and child windows");
    public static WebPage TitleBar { get; } = new("docs/title-bar/", "Title bar");
    public static WebPage Buttons { get; } = new("docs/buttons/", "Buttons, check boxes and sliders");
    public static WebPage TextFields { get; } = new("docs/text-fields/", "Text fields");
    public static WebPage Forms { get; } = new("docs/forms/", "Forms and validation");
    public static WebPage Pickers { get; } = new("docs/pickers/", "Date, time and color pickers");
    public static WebPage Commands { get; } = new("docs/commands/", "Commands and shortcuts");
    public static WebPage Menus { get; } = new("docs/menus/", "Menus and the command palette");
    public static WebPage Dialogs { get; } = new("docs/dialogs/", "Dialogs, tooltips and toasts");
    public static WebPage DragAndDrop { get; } = new("docs/drag-and-drop/", "Drag and drop");
    public static WebPage Lists { get; } = new("docs/lists/", "Lists and tiles");
    public static WebPage FilterAndGroup { get; } = new("docs/filter-and-group/", "Filtering, sorting and grouping");
    public static WebPage Trees { get; } = new("docs/trees/", "Trees");
    public static WebPage Grids { get; } = new("docs/grids/", "Data grids");
    public static WebPage CellGrids { get; } = new("docs/cell-grids/", "Cell grids");
    public static WebPage Logs { get; } = new("docs/logs/", "Log view");
    public static WebPage LiveValues { get; } = new("docs/live-values/", "Live data");
    public static WebPage Gauges { get; } = new("docs/gauges/", "Progress bars, meters and gauges");
    public static WebPage Charts { get; } = new("docs/charts/", "Charts");
    public static WebPage Canvas { get; } = new("docs/canvas/", "Canvas");
    public static WebPage Scenes { get; } = new("docs/3d-scenes/", "Embed a 3D scene");
    public static WebPage Documents { get; } = new("docs/documents/", "Documents and large texts");
    public static WebPage CodeEditor { get; } = new("docs/code-editor/", "Code editor");
    public static WebPage Colors { get; } = new("docs/colors/", "Colors, density and text size");
    public static WebPage Motion { get; } = new("docs/motion/", "Animations");
    public static WebPage LongWork { get; } = new("docs/long-work/", "Progress and cancellation");
}
