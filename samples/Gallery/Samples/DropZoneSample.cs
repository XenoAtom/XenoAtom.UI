// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Samples;

/// <summary>A place for files that are sent one after the other. It shows how far it is, and then what it has.</summary>
internal static class DropZoneSample
{
    public static Visual Create()
    {
        var sent = new BindableList<FileGrant>([]);
        var zone = new DropZone("Drop files to send them")
        {
            Hint = "Of any kind, as many as you like",
            Height = 280,
            Content = CreateList(sent),
        };
        zone.ShowsContent(() => sent.Count > 0);
        return zone.TakeFiles(async files =>
        {
            for (var i = 0; i < files.Count; i++)
            {
                zone.Progress = (double)i / files.Count;

                // Here an app sends the file.
                await Task.Delay(400);
                sent.Add(files[i]);
            }
        });
    }

    private static Visual CreateList(BindableList<FileGrant> files)
        => new ListView<FileGrant, FileGrant>(
            files,
            static file => file)
        {
            ItemContent = static (file, _) => new HStack(
                    new Icon(Icons.Check) { Color = ThemeColor.OkInk },
                    new TextBlock(() => file.Value.Name)
                        .Trimming(TextTrimming.Middle)) { Spacing = 8 },
            Name = "Sent",
            ItemText = static file => file.Name,
        };
}
