// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace Gallery.Samples;

/// <summary>A note without a title, and a window that waits for an answer.</summary>
internal static class WindowsSample
{
    public static Visual Create()
    {
        var name = new State<string>("Mika");
        return new VStack(
            new TextBlock(() => $"Hello {name.Value}"),
            new WrapStack(
                new Button("A note").Click(static () => Application.Current.Show(CreateNote())),
                new Button("Another name…").Click(async () => name.Value = await AskNameAsync(name.Value) ?? name.Value)) { Spacing = 8, LineSpacing = 8 }) { Spacing = 12 };
    }

    private static Window CreateNote()
    {
        var note = new Window("Note") { Width = 200, Height = 120, FrameKind = WindowFrameKind.None, TitleBar = null, IsMovedByContent = true };
        note.Content = new VStack(new TextBlock("Drag me anywhere."), new Button("Close").Click(note.Close)) { Spacing = 12, Padding = new InsetsF64(16) };
        return note;
    }

    private static async Task<string?> AskNameAsync(string name)
    {
        string? answer = null;
        var text = new State<string>(name);
        var window = new Window("Another name") { IsModal = true, Owner = Application.Current.Windows[0], SizeToContent = true };
        window.Content = new VStack(
            new TextBox { Name = "Name", Width = 200 }.Text(text),
            new Button("Take it").Primary().Click(() =>
            {
                answer = text.Value;
                window.Close();
            })) { Spacing = 12, Padding = new InsetsF64(16) };
        await Application.Current.ShowAsync(window);
        return answer;
    }
}
