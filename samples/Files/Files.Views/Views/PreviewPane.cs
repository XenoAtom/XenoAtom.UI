// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Files.Views;

/// <summary>What is known of the selected file, and what is in it.</summary>
internal static class PreviewPane
{
    public static Visual Create(FilesSession session, FilePreview preview, TimeZoneInfo zone)
    {
        var view = session.View;
        var several = new Computed<int>(() => preview.Entry is null ? view.GetSelected().Count : 0);
        return new ZStack(
            new If(() => preview.Entry is null, () => new TextBlock(() => several.Value > 1 ? $"{FileTexts.GetCount(several.Value, "item", "items")} are selected" : "Select a file to see what is in it") { Wrapping = TextWrapping.Wrap, Color = ThemeColor.InkSoft }),
            new If(() => preview.Entry is not null, () => new DockLayout()
                .Top(new VStack(
                    new TextBlock(() => preview.Entry?.Name ?? "").Kind(TextKind.Heading).Wrapping(TextWrapping.Wrap),
                    new TextBlock(() => preview.Entry is { } entry ? GetDetails(entry, zone) : "").Color(ThemeColor.InkSoft).Wrapping(TextWrapping.Wrap),
                    new TextBlock(() => preview.Content?.Note ?? "").Color(ThemeColor.InkSoft).Wrapping(TextWrapping.Wrap).IsVisible(() => preview.Content?.Note is not null)) { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new InsetsF64(0, 0, 0, 12) })
                .Center(new ComputedVisual(() => CreateContent(preview.Content)))));
    }

    private static string GetDetails(FileEntry entry, TimeZoneInfo zone)
        => entry.Kind == FileKind.File ? $"{FileTexts.GetKind(entry)}, {FileTexts.GetSize(entry.Size)}\nChanged {FileTexts.GetDate(entry.Modified, zone)}" : $"{FileTexts.GetKind(entry)}\nChanged {FileTexts.GetDate(entry.Modified, zone)}";

    private static Visual CreateContent(PreviewContent? content)
    {
        if (content?.Picture is { } picture)
        {
            return new Image(picture) { Name = "Preview", Fit = ImageFit.Contain, VerticalAlignment = VerticalAlignment.Top, MaxWidth = picture.Width, MaxHeight = picture.Height };
        }

        if (content?.Text is not { Length: > 0 } text)
        {
            return new VStack();
        }

        var lines = new LogDocument();
        lines.Add(text);
        if (content.IsCut)
        {
            lines.Add(LogSeverity.Debug, $"The first {FileTexts.GetSize(FilePreview.LongestText)}. There is more in the file.");
        }

        return new LogView(lines) { Name = "Preview", ShowsTime = false, SourceWidth = 0, IsFollowing = false, Wrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Stretch, HorizontalAlignment = HorizontalAlignment.Stretch };
    }
}
