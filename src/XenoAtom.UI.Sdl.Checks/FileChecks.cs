// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>The dialogs of the system for files. No test can show one.</summary>
internal static partial class FileChecks
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    public static (string Name, Action<CheckOptions> Run)[] All { get; } =
    [
        ("file-dialog", AsksForAFile),
        ("file-dialog-close", ClosesWithADialog),
    ];

    private static void AsksForAFile(CheckOptions options)
    {
        CheckRun.Start(options, static () => Create("Files"), async (run, window) =>
        {
            RequireMacOS();
            var folder = Directory.CreateTempSubdirectory("xaui-dialog-");
            try
            {
                var canceled = FileDialog.OpenAsync(window, new FileDialogFilter("Pictures", ["png"])).AsTask();
                await run.Until(() => HasSheet(run, window));
                CheckRun.IsTrue(!canceled.IsCompleted);
                await End(run, window, isAccepted: false);
                await run.Until(() => canceled.IsCompleted);
                CheckRun.IsTrue(await canceled is null);
                await run.Until(() => !HasSheet(run, window));

                // The window still draws, and shows another dialog.
                var chosen = new FileDialog(FileDialogKind.Folder) { StartFolder = new FileGrant(folder.FullName) }.ShowAsync(window).AsTask();
                await run.Until(() => HasSheet(run, window));
                await run.Settle();
                await End(run, window, isAccepted: true);
                await run.Until(() => chosen.IsCompleted);
                CheckRun.AreEqual(folder.Name, (await chosen).Single().Name);

                using var end = new CancellationTokenSource();
                await run.Until(() => !HasSheet(run, window));
                var given = new FileDialog(FileDialogKind.Save) { SuggestedName = "a/b.txt" }.ShowAsync(window, end.Token).AsTask();
                await run.Until(() => HasSheet(run, window));
                end.Cancel();
                await run.Until(() => given.IsCompleted);
                CheckRun.IsTrue(given.IsCanceled);
                await run.Until(() => !HasSheet(run, window));
            }
            finally
            {
                folder.Delete(recursive: true);
            }
        });
    }

    private static void ClosesWithADialog(CheckOptions options)
    {
        CheckRun.Start(options, static () => Create("Main"), async (run, window) =>
        {
            RequireMacOS();
            var second = Create("Second");
            window.Application!.Show(second);
            await run.UntilFirstDrawn(() => run.Platform.GetFrames(second) > 0);
            var files = new FileDialog(FileDialogKind.Open).ShowAsync(second).AsTask();
            await run.Until(() => HasSheet(run, second));
            second.Close();
            await run.Until(() => files.IsCompleted);
            CheckRun.IsTrue((await files).Count == 0);
            await run.Settle();
            var frames = run.Platform.GetFrames(window);
            window.Content = new TextBlock("After it");
            await run.Until(() => run.Platform.GetFrames(window) > frames);
        });
    }

    private static Window Create(string title) => new(title) { Width = 640, Height = 400, Content = new TextBlock(title) };

    private static void RequireMacOS()
    {
        if (!OperatingSystem.IsMacOS())
        {
            throw new CheckSkippedException("This drives the dialog of macOS.");
        }
    }

    private static bool HasSheet(CheckRun run, Window window) => run.Platform.Do(() => OperatingSystem.IsMacOS() && MacDialogs.GetSheet(run.Platform.Get(window).Inner.NativeWindow) != 0).GetAwaiter().GetResult();

    /// <summary>Ends the dialog as its buttons do. No program can press that of the choice: the dialog is one of another process.</summary>
    private static Task<bool> End(CheckRun run, Window window, bool isAccepted) => run.Platform.Do(() =>
    {
        if (OperatingSystem.IsMacOS())
        {
            var handle = run.Platform.Get(window).Inner.NativeWindow;
            Send(SdlWindow.GetPointer(handle, SDL_PROP_WINDOW_COCOA_WINDOW_POINTER), sel_registerName("endSheet:returnCode:"), MacDialogs.GetSheet(handle), isAccepted ? 1 : 0);
        }

        return true;
    });

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector, nint sheet, nint code);
}
