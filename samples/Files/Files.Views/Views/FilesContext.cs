// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Input;

namespace Files.Views;

/// <summary>What all parts of one window share.</summary>
internal sealed class FilesContext
{
    private readonly Application _application = Application.Current;

    public FilesContext(FilesSession session, Window window)
    {
        (Session, Window) = (session, window);
        Contents = new FileContents(session.Source, MayLookInside);
    }

    /// <summary>Gets the disk.</summary>
    public FilesSession Session { get; }

    /// <summary>Gets the window.</summary>
    public Window Window { get; }

    /// <summary>Gets the small pictures and the waves.</summary>
    public FileContents Contents { get; }

    /// <summary>Gets or sets what shows a second folder beside the open one, or takes it away.</summary>
    public Command TwoFolders { get; set; } = null!;

    /// <summary>Gets or sets what shows the preview, or takes it away.</summary>
    public Command Preview { get; set; } = null!;

    /// <summary>Gets how large the texts are, 1 for the usual size.</summary>
    public double TextScale => _application.Theme.TextScale;

    /// <summary>Says something at the edge of the window. What has waited for a disk or another app can come after the window has gone, and then nobody hears it.</summary>
    /// <param name="text">The text.</param>
    /// <param name="command">What somebody can do about it.</param>
    public void Say(string text, Command? command = null)
    {
        if (!Session.HasEnded)
        {
            _ = command is null ? Toast.Show(Window, VisibleText.OfLines(text)) : Toast.Show(Window, VisibleText.OfLines(text), command);
        }
    }

    /// <summary>Gets the color of a folder in a list. One without a color of its own has the one of the folder around it, and <see langword="null"/> when that has none either.</summary>
    public ThemeColor? GetColor(FileEntry entry, Folder? around)
    {
        _ = Session.Version;
        return FileHues.Get((entry.IsFolder && around is not null && around.IsAt(entry.Folder) && around.Known.TryGetValue(entry.Name, out var folder) ? folder : around));
    }

    /// <summary>
    /// Gets whether the app may read a folder that nobody has opened, to show a picture of it. macOS asks the user before an app reads the desktop, the documents, the downloads and other disks, and
    /// such a question must follow from what the user does.
    /// </summary>
    public bool MayLookInside(FileEntry entry)
        => !entry.Name.StartsWith('.') && !Session.Places.Any(place => place.Path == entry.Folder || place.Path == entry.Path) && !Session.Shortcuts.Any(place => place.Path == entry.Path);
}
