// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.JsonRpc;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Mcp.Agents;
using XenoAtom.UI.Mcp.Offline;

namespace XenoAtom.UI.Mcp;

/// <summary>Gives files to the application: the answer to a dialog that nobody sees, or a drop from another application.</summary>
internal sealed partial class InspectedApp
{
    private const int MaxFiles = 100;

    private Task<ActResult> GiveFilesAsync(InputRequest request, CancellationToken cancellationToken)
    {
        if (request.Text is not null)
        {
            // Without this, a tool of an older version would cancel the dialog.
            throw Refuse("The paths belong into the files, and not into the text.");
        }

        string[] paths = [.. request.Files ?? []];
        if (paths.Length > MaxFiles)
        {
            throw Refuse($"At most {MaxFiles} files can be given at once.");
        }

        if (paths.FirstOrDefault(static path => !Path.IsPathFullyQualified(path)) is { } relative)
        {
            throw Refuse($"A file has a full path, and not \"{Cut(relative, 200)}\".");
        }

        return request.Node is { } node ? DropAsync(node, paths, cancellationToken) : AnswerDialogAsync(paths, cancellationToken);
    }

    /// <summary>Answers the dialog that is open first. Without a path it is canceled.</summary>
    private Task<ActResult> AnswerDialogAsync(string[] paths, CancellationToken cancellationToken) => ChangeAsync(
        _ =>
        {
            if (application.WindowLoop.Platform is not OfflinePlatform { FileDialogs: var dialogs })
            {
                throw Refuse("The windows of this app are on a screen, and so are its dialogs: only a person can answer them. Give a node to drop files on it, or start the app with \"offline\".");
            }

            if (dialogs.Open is not [var dialog, ..])
            {
                throw Refuse("The app waits for no file. Give a node to drop files on it.");
            }

            // A dialog of a system lets nobody choose these.
            if (paths.Length > 1 && !dialog.AllowsSeveral)
            {
                throw Refuse("The app wants only one path.");
            }

            if (dialog.Kind == FileDialogKind.Open && Array.Find(paths, static path => !File.Exists(path)) is { } file)
            {
                throw Refuse($"There is no file {file}.");
            }

            if (dialog.Kind == FileDialogKind.Folder && Array.Find(paths, static path => !Directory.Exists(path)) is { } folder)
            {
                throw Refuse($"There is no folder {folder}.");
            }

            // Another call can have answered it at this moment.
            return (dialogs.Take()?.Answer.TrySetResult(new FileList(paths)) == true, false);
        },
        afterChange: null,
        cancellationToken);

    /// <summary>Drops files on a node, as from another application.</summary>
    private async Task<ActResult> DropAsync(string node, string[] paths, CancellationToken cancellationToken)
    {
        if (paths.Length == 0)
        {
            throw Refuse("Say which files are dropped.");
        }

        return await ShowAsync(
            "drop files",
            node,
            () =>
            {
                Window? window = null;
                PointF64 place = default;
                return ChangeAsync(
                    inspector =>
                    {
                        var visual = inspector.GetVisual(Resolve(inspector, node))!;
                        window = visual.SystemWindow!;
                        place = (GetShown(visual, window) ?? throw new JsonRpcException(InspectedAppErrors.NotVisible, "Nobody can see the node, so nothing can be dropped on it.")).Center;
                        return (true, false);
                    },
                    () => SendDropAsync(window!, place, new DropContent { Files = new FileList(paths) }, cancellationToken),
                    cancellationToken);
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> SendDropAsync(Window window, PointF64 place, DropContent content, CancellationToken cancellationToken)
    {
        // The app says after the first events whether it takes the files.
        foreach (var kind in new[] { InputEventKind.DragEntered, InputEventKind.DragMoved, InputEventKind.Dropped })
        {
            var sent = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _desk.Post(windows =>
            {
                if (window.View is not { } root)
                {
                    sent.TrySetResult(false);
                    return;
                }

                var (view, position) = windows.FindPointerView(root, place);
                var time = ApplicationInfo.GetTime(application.TimeProvider);
                view.Drag(new InputEvent { Kind = kind, Position = position, Time = time, IsFromProgram = true }, kind == InputEventKind.Dropped ? content : null);
                sent.TrySetResult(true);
            });
            if (!await sent.Task.WaitAsync(options.Patience, cancellationToken).ConfigureAwait(false))
            {
                return false;
            }

            await CallAsync(static _ => true, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }
}
