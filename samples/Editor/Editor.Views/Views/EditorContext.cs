// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using XenoAtom.UI;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace Editor.Views;

/// <summary>What the views of a window share.</summary>
internal sealed class EditorContext(EditorSession session, Window window)
{
    private readonly Application _application = Application.Current;

    /// <summary>Gets what is open.</summary>
    public EditorSession Session => session;

    /// <summary>Gets the window.</summary>
    public Window Window => window;

    /// <summary>Gets the application.</summary>
    public Application Application => _application;

    /// <summary>Gets how large the texts are, 1 for the usual size.</summary>
    public double TextScale => _application.Theme.TextScale;

    /// <summary>Gets all that can be done, with the keys.</summary>
    public EditorCommands Commands { get; set; } = null!;

    /// <summary>Says something at the edge of the window. What has waited for a disk can come after the window has gone, and then nobody hears it.</summary>
    /// <param name="text">The text. It can have names from the disk as they are.</param>
    /// <param name="command">What somebody can do about it.</param>
    public void Say(string text, Command? command = null)
    {
        if (!session.HasEnded)
        {
            text = VisibleText.Of(text);
            _ = command is null ? Toast.Show(window, text) : Toast.Show(window, text, command);
        }
    }

    /// <summary>Gets the words for a number of things.</summary>
    public static string GetCount(int count, string one, string many) => count == 1 ? $"1 {one}" : $"{count.ToString("N0", System.Globalization.CultureInfo.CurrentCulture)} {many}";
}

/// <summary>The commands that several views show.</summary>
internal sealed class EditorCommands
{
    public required Command NewText { get; init; }

    public required Command OpenFile { get; init; }

    public required Command OpenFolder { get; init; }

    public required Command GoToFile { get; init; }

    public required Command FindInFiles { get; init; }

    public required Command Split { get; init; }

    public required Command RunCommand { get; init; }

    public required Command ShowTree { get; init; }

    public required Command ShowProblems { get; init; }

    public required Command ShowOutput { get; init; }

    public required Command Build { get; init; }

    public required Command Test { get; init; }

    public required Command Stop { get; init; }
}
