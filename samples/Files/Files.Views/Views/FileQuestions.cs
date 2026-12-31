// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Files.Views;

/// <summary>Asks the questions of one work with dialogs. The work waits on its own thread meanwhile.</summary>
internal sealed class FileQuestions(Window window, TimeZoneInfo zone, BackgroundTask task) : IFileQuestions
{
    private const double WidestText = 420;

    // The words are those of the user: what happens, and not what the app does for it.
    private static readonly DialogButton s_replace = new("Replace") { IsDangerous = true };
    private static readonly DialogButton s_putTogether = new("Put together") { IsMain = true };
    private static readonly DialogButton s_keepBoth = new("Keep both") { IsMain = true };
    private static readonly DialogButton s_keepBothFolders = new("Keep both");
    private static readonly DialogButton s_skip = new("Skip");
    private static readonly DialogButton s_delete = new("Delete for good") { IsDangerous = true };
    private static readonly DialogButton s_keep = new("Keep") { IsSafe = true };

    public ConflictAnswer AskConflict(FileConflict conflict, CancellationToken cancellationToken) => Ask(async () =>
    {
        var isForAll = new State<bool>(false);
        var name = VisibleText.Of(Path.GetFileName(conflict.Target));
        var folder = VisibleText.Of(Path.GetFileName(Path.GetDirectoryName(conflict.Target)) ?? "");
        var content = new VStack(
            CreateText(conflict.AreFolders ? "What is in both folders can come together in one. Files with the same name are asked about." : $"New: {GetDetails(conflict.New, conflict.Old)}\nThere: {GetDetails(conflict.Old, conflict.New)}"),
            new CheckBox("Do the same for all others like this").IsOn(isForAll).IsVisible(conflict.HasMore)) { Spacing = 12 };
        List<DialogButton> buttons = conflict.AreFolders ? [s_putTogether, s_keepBothFolders] : [s_keepBoth];
        if (conflict.CanReplace)
        {
            buttons.Add(s_replace);
        }

        var answer = await ShowAsync(new Dialog(string.IsNullOrEmpty(folder) ? $"{name} is there already" : $"{name} is in {folder} already", content, [.. buttons, s_skip, DialogButton.Cancel]), cancellationToken);
        return new ConflictAnswer(answer == s_replace ? ConflictChoice.Replace : answer == s_putTogether ? ConflictChoice.PutTogether : answer == s_skip ? ConflictChoice.Skip : ConflictChoice.KeepBoth, isForAll.Value);
    }, cancellationToken);

    public bool AskDelete(IReadOnlyList<string> paths, string reason, bool isReplaced, CancellationToken cancellationToken) => Ask(async () =>
    {
        const int MostNames = 5;
        var names = string.Join('\n', paths.Take(MostNames).Select(GetName)) + (paths.Count > MostNames ? $"\n{FileTexts.GetCount(paths.Count - MostNames, "other", "others")}" : "");
        var what = paths.Count == 1 ? GetName(paths[0]) : FileTexts.GetCount(paths.Count, "item", "items");
        var details = $"The trash does not take {(paths.Count == 1 ? "it" : "them")}: {VisibleText.OfLines(reason)}\nNobody can bring {(paths.Count == 1 ? "it" : "them")} back after this.";
        var answer = await ShowAsync(new Dialog(isReplaced ? $"Delete the old {what} for good?" : $"Delete {what} for good?", CreateText(paths.Count == 1 ? details : $"{names}\n\n{details}"), s_delete, s_keep), cancellationToken);
        return answer == s_delete;
    }, cancellationToken);

    public string? AskName(string name, string folder, string possible, CancellationToken cancellationToken) => Ask(async () =>
    {
        var text = new State<string>(possible);
        var box = new TextBox { Name = "Name", MaxWidth = WidestText, HorizontalAlignment = HorizontalAlignment.Stretch }.Text(text).Validate(static name => FileNames.Check(name));
        var use = new DialogButton("Use this name") { IsMain = true, CanChoose = () => FileNames.Check(text.Value) is null };
        var answer = await ShowAsync(new Dialog("Choose another name", new VStack(CreateText($"The disk with {GetName(folder)} does not allow {VisibleText.Of(name)}."), box) { Spacing = 12 }, use, s_skip, DialogButton.Cancel), cancellationToken);
        return answer == use ? text.Value : null;
    }, cancellationToken);

    private static string GetName(string path) => VisibleText.Of(Path.GetFileName(path));

    private static TextBlock CreateText(string text) => new(text) { Color = ThemeColor.InkSoft, MaxWidth = WidestText, Wrapping = TextWrapping.Wrap };

    private string GetDetails(EntryStamp stamp, EntryStamp other)
        => stamp.Kind == FileKind.File
            ? $"{FileTexts.GetSize(stamp.Size)}, changed {FileTexts.GetWholeDate(stamp.Modified, zone)}{(other.Kind == FileKind.File && stamp.Modified > other.Modified ? ", newer" : "")}"
            : stamp.Kind == FileKind.Folder ? "a folder" : "a link";

    /// <summary>Shows a dialog. "Cancel" is for the whole work, and a work that ends takes its question away.</summary>
    private async Task<DialogButton> ShowAsync(Dialog dialog, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var answer = dialog.ShowAsync(window);
        var dispatcher = window.Dispatcher;
        await using (cancellationToken.Register(() => DiskThread.Tell(dispatcher, static dialog => dialog.Close(), dialog)))
        {
            var button = await answer;
            if (button == DialogButton.Cancel)
            {
                task.Cancel();
                throw new OperationCanceledException(task.CancellationToken);
            }

            return button;
        }
    }

    /// <summary>Asks on the UI thread, and waits on the thread of the work.</summary>
    private T Ask<T>(Func<Task<T>> ask, CancellationToken cancellationToken)
    {
        var answer = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Dispatcher.Post(static async state =>
        {
            try
            {
                state.Answer.SetResult(await state.Ask());
            }
            catch (OperationCanceledException)
            {
                state.Answer.TrySetCanceled();
            }
            catch (InvalidOperationException exception)
            {
                // The window has closed.
                state.Answer.TrySetException(new OperationCanceledException(exception.Message));
            }
        }, (Ask: ask, Answer: answer));
        return answer.Task.WaitAsync(cancellationToken).GetAwaiter().GetResult();
    }
}
