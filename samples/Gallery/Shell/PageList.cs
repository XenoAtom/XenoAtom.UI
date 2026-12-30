// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Pages;

namespace Gallery.Shell;

/// <summary>All pages, in the order of the list.</summary>
internal static class PageList
{
    public static GalleryPage[] All { get; } = [.. BasePages.All, .. ActPages.All, .. ChoosePages.All, .. EditPages.All, .. CodePages.All, .. ShowPages.All, .. ChartPages.All, .. CanvasPages.All, .. FlowPages.All, .. DataPages.All, .. PlacePages.All, .. AbovePages.All];

    /// <summary>Finds a page by its name, without its spaces: <c>TextBox</c> or <c>textbox</c> for "Text box".</summary>
    public static GalleryPage? Find(string name) => Array.Find(All, page => Shorten(page.Name).Equals(Shorten(name), StringComparison.OrdinalIgnoreCase));

    private static string Shorten(string name) => name.Replace(" ", "", StringComparison.Ordinal);
}
