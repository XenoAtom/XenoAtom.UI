// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using Sheets.Shell;
using Sheets.Views;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace Sheets.Tests;

/// <summary>The window of the app with a document.</summary>
internal sealed class SheetsBench : IDisposable
{
    // The window draws its title, as on each desktop.
    private static readonly TestOptions s_desktop = new()
    {
        Features = new TestOptions().Features | PlatformFeatures.WindowParts,
        Start = new DateTimeOffset(2026, 12, 31, 16, 20, 0, TimeSpan.Zero),
    };

    /// <summary>Opens the window.</summary>
    /// <param name="size">How large it is.</param>
    /// <param name="theme">The look.</param>
    /// <param name="create">Makes the document. By default it is the one of the app.</param>
    public SheetsBench(SizeF64? size = null, Theme? theme = null, Func<Workbook>? create = null)
    {
        SheetsWindow sheets = null!;
        App = new TestApplication(() =>
        {
            Application.Current.Use(theme ?? Theme.Nocturne);
            var window = SheetsWindow.Create(create?.Invoke() ?? SampleBook.Create(Application.Current.TimeProvider), SampleBook.Name, out sheets);
            if (size is { } room)
            {
                (window.Width, window.Height) = (room.Width, room.Height);
            }

            return window;
        }, s_desktop);
        Window = sheets;
        App.Activate();
        App.FinishMotion();
    }

    public TestApplication App { get; }

    public SheetsWindow Window { get; }

    public BookView View => Window.View;

    public CellGrid Grid => View.Grid;

    public Workbook Book => View.Book;

    public void Dispose() => App.Dispose();
}
