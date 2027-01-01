// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspector.Model;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>Saves a recording. Before that it shows each text of the app that can be in the file, and a person says which ones may.</summary>
internal static class SaveDialog
{
    public static FileDialogFilter Filter { get; } = new("Recordings", [RecordingFile.Extension]);

    public static async Task ShowAsync(InspectorSession session, Window window)
    {
        if (await session.CreateDraftAsync() is not { } draft || window.Application is null)
        {
            return;
        }

        var (hasNames, hasValues, hasMessages) = (new State<bool>(true), new State<bool>(false), new State<bool>(false));
        var save = new DialogButton("Save") { IsMain = true };
        var content = new VStack(
            new TextBlock($"The file has the name of the app, the times of {Count(draft.Recording.Frames.Sum(static frames => frames.Frames.Count), "frame")}, {Count(draft.Recording.Changes.Count, "change")}, and the type and the place of {Count(draft.Recording.Nodes.Count, "visual")}. It has no secret, no picture and no text of the tree."),
            new TextBlock("It can also have these texts. Look whether somebody else may read them:"),
            CreatePart("Ids of visuals and names of values", hasNames, draft.Names, null),
            CreatePart("Values and pressed keys", hasValues, draft.Values, draft.HasApp ? null : "The app has ended, so nobody can say which values are a secret."),
            CreatePart("Exceptions and warnings", hasMessages, draft.Messages, draft.HasApp ? null : "The app has ended, so nobody can say which messages quote a secret."))
        { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Stretch };
        if (await new Dialog("Save a recording", content, save, DialogButton.Cancel).ShowAsync(window) != save
            || await FileDialog.SaveAsync(window, draft.GetFileName(), Filter) is not { } file)
        {
            return;
        }

        var texts = (hasNames.Value ? RecordingTexts.Names : 0) | (hasValues.Value ? RecordingTexts.Values : 0) | (hasMessages.Value ? RecordingTexts.Messages : 0);
        if (await session.SaveAsync(draft, texts, file) is { } problem && window.Application is not null)
        {
            await Dialog.AskAsync(window, $"{file.Name} was not saved.", problem, new DialogButton("Close"));
        }
    }

    private static VStack CreatePart(string name, State<bool> isIn, IReadOnlyList<string> texts, string? missing) => new VStack(
        new CheckBox($"{name} ({texts.Count.ToString("N0", CultureInfo.CurrentCulture)})").IsOn(isIn).IsEnabled(texts.Count > 0),
        new TextBlock(missing ?? "") { Color = ThemeColor.InkSoft, IsVisible = missing is not null },
        new ListView<(int Index, string Text), int>([.. texts.Index()], static text => text.Index)
        {
            // All of them, because all of them are written.
            ItemContent = static (text, _) => new TextBlock(() => text.Value.Text) { Kind = TextKind.Code, Color = ThemeColor.InkSoft, Wrapping = TextWrapping.Wrap },
            MaxHeight = 112,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            IsVisible = texts.Count > 0,
            Name = name,
            ItemText = static text => text.Text,
        }) { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch };

    private static string Count(int count, string what) => $"{count.ToString("N0", CultureInfo.CurrentCulture)} {what}{(count == 1 ? "" : "s")}";
}
