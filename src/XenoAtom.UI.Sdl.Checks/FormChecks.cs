// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Tests;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>A form, a menu in a menu, a dialog, a hint and a toast in a real window: with the pointer alone, and with the keyboard alone.</summary>
internal static class FormChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("form with the pointer", UsesThePointer), ("form with the keyboard", UsesTheKeyboard), ("dialog window", OpensADialogWindow)];

    private static void UsesThePointer(CheckOptions options)
    {
        var form = new DocumentForm();
        Start(options, form, async (run, window) =>
        {
            if (!run.User.CanActivate)
            {
                await UseATool(run, window, form);
                return;
            }

            // The hint of a button opens after a moment, and goes with the press.
            window.Activate();
            await run.Until(() => window.IsActive);
            run.User.Click(form.New);
            await IsDone(run, form, "new");
            run.User.Move(window, RealUser.GetCenter(form.SaveButton));
            await run.Until(() => window.Layers is [{ IsPassive: true }]);
            await run.Settle();
            await run.ShowsItsScene(window);
            run.User.Click(form.SaveButton);
            await IsDone(run, form, "saved");
            await IsClosed(run, window);

            // The menu of the right button, beside the field and larger than the window.
            var center = RealUser.GetCenter(form.Name);
            run.User.Move(window, center);
            await run.Until(() => form.Name.IsHovered);
            run.User.Press(PointerButton.Right);
            run.User.Release(PointerButton.Right);
            await MenuChecks.IsShown(run, window, 1);
            run.User.Click(form.Copy);
            await IsDone(run, form, "copied");
            await IsClosed(run, window);

            // A menu in a menu.
            run.User.Click(form.More);
            await MenuChecks.IsShown(run, window, 1);
            run.User.Move(window, RealUser.GetCenter(form.Export));
            await MenuChecks.IsShown(run, window, 2);
            run.User.Click(form.Pdf);
            await IsDone(run, form, "exported");
            await IsClosed(run, window);

            // The command of a menu opens a dialog, when the menu has gone.
            run.User.Click(form.More);
            await MenuChecks.IsShown(run, window, 1);
            run.User.Click(form.RemoveItem);
            await ShowsADialog(run, window, form);
            run.User.Click(Find(window, "Remove"));
            await IsDone(run, form, "Remove");
            CheckRun.IsTrue(form.Dialog!.IsAnsweredByPerson);
            await ShowsAToast(run, window, form);
            run.User.Click(Find(window, "Undo"));
            await IsDone(run, form, "undone");
            await IsClosed(run, window);
        });
    }

    private static void UsesTheKeyboard(CheckOptions options)
    {
        var form = new DocumentForm();
        Start(options, form, async (run, window) =>
        {
            if (!run.User.CanActivate)
            {
                throw new CheckSkippedException($"No program can play the user with {run.Platform.Driver}.");
            }

            window.Activate();
            await run.Until(() => window.IsActive);
            await Type(Key.Tab, "New");
            await Type(Key.Enter, "New", "new");
            await Type(Key.Right, "Save");
            run.User.Type(Key.S, KeyModifiers.Control);
            await IsDone(run, form, "saved");
            await Type(Key.Tab, "Name");
            run.User.Type(Key.F10, KeyModifiers.Shift);
            await HasTheKeyboard("Copy");
            await MenuChecks.IsShown(run, window, 1);
            await Type(Key.Down, "Paste");
            await Type(Key.Enter, "Name", "pasted");
            await IsClosed(run, window);

            run.User.Type(Key.Tab, KeyModifiers.Shift);
            await HasTheKeyboard("New");
            await Type(Key.End, "More");
            await Type(Key.Enter, "Rename…");
            await MenuChecks.IsShown(run, window, 1);
            await Type(Key.Down, "Export");
            await Type(Key.Right, "As sound");
            await MenuChecks.IsShown(run, window, 2);
            await Type(Key.Down, "As a picture");
            await Type(Key.Enter, "More", "exported");
            await IsClosed(run, window);

            // A field in a dialog has the keyboard and its text selected, and Enter gives the main answer.
            await Type(Key.Enter, "Rename…");
            await Type(Key.Enter, "New name");
            await ShowsADialog(run, window, form);
            run.User.Type(Key.F);
            run.User.Type(Key.U);
            await run.Until(() => form.NewName!.Text == "fu");
            await Type(Key.Enter, "More", "renamed to fu");
            CheckRun.AreEqual("fu", form.Name.Text);

            // Escape gives the safe answer.
            await Type(Key.Enter, "Rename…");
            await Type(Key.End, "Remove…");
            await Type(Key.Enter, "Keep");
            await ShowsADialog(run, window, form);
            await Type(Key.Escape, "More", "Keep");
            CheckRun.IsTrue(form.Dialog!.IsAnsweredByPerson);
            await IsClosed(run, window);

            await Type(Key.Enter, "Rename…");
            await Type(Key.End, "Remove…");
            await Type(Key.Enter, "Keep");
            await Type(Key.Tab, "Remove");
            await Type(Key.Enter, "More", "Remove");
            await ShowsAToast(run, window, form);
            await Type(Key.F6, "Undo");
            await Type(Key.Enter, "More", "undone");
            await IsClosed(run, window);

            async Task Type(Key key, string focused, string done = "")
            {
                run.User.Type(key);
                await IsDone(run, form, done);
                await HasTheKeyboard(focused);
            }

            async Task HasTheKeyboard(string name)
            {
                try
                {
                    await run.Until(() => DocumentForm.GetFocused(window) == name);
                }
                catch (CheckFailedException)
                {
                    throw new CheckFailedException($"{name} has the keyboard, and not {DocumentForm.GetFocused(window)}");
                }
            }
        });
    }

    /// <summary>A dialog without an owner is a window. It is as large as its content, and the user closes it as each window.</summary>
    private static void OpensADialogWindow(CheckOptions options) => CheckRun.Start(options, () => new Window("Owner") { Width = 200, Height = 100 }, async (run, window) =>
    {
        var dialog = new Dialog("Remove the piece?", new TextBlock("Its sounds stay in the library."), DialogButton.OK, DialogButton.Cancel);
        var answer = dialog.ShowAsync();
        var own = window.Application!.Windows[^1];
        await run.ShowsItsScene(own);
        CheckRun.IsTrue(own.Size is { Width: > 300 and < 500, Height: > 100 and < 200 }, $"The window has the size of its content: {own.Size}");
        if (run.User.CanActivate)
        {
            run.User.Close(own);
        }
        else
        {
            own.RequestClose();
        }

        await run.Until(() => answer.IsCompleted);
        CheckRun.AreEqual("Cancel", (await answer).Text);
        CheckRun.IsTrue(!dialog.IsAnsweredByPerson);
        CheckRun.AreEqual(1, window.Application!.Windows.Count);
    });

    // So small that the menus get windows of their own, and large enough for the dialog.
    private static void Start(CheckOptions options, DocumentForm form, Func<CheckRun, Window, Task> script) => CheckRun.Start(options, () => form.CreateWindow(380, 160), async (run, window) =>
    {
        PopupChecks.RequirePopups(window);
        await script(run, window);
    });

    /// <summary>Nobody plays the user with Wayland, so a tool does what it can.</summary>
    private static async Task UseATool(CheckRun run, Window window, DocumentForm form)
    {
        await MayPress(form.New, "new");
        await MayPress(form.More, "");
        await MenuChecks.IsShown(run, window, 1);
        CheckRun.IsTrue(AppInspector.Get(window.Application!).Perform(form.Export.GetNodeRef(), SemanticActions.Expand, default));
        await MenuChecks.IsShown(run, window, 2);
        await MayPress(form.Pdf, "exported");
        await IsClosed(run, window);
        await MayPress(form.More, "");
        await MenuChecks.IsShown(run, window, 1);
        await MayPress(form.RemoveItem, "");
        await ShowsADialog(run, window, form);
        await MayPress(Find(window, "Remove"), "Remove");
        CheckRun.IsTrue(!form.Dialog!.IsAnsweredByPerson, "A tool is no person.");
        await ShowsAToast(run, window, form);
        await MayPress(Find(window, "Undo"), "undone");
        await IsClosed(run, window);

        async Task MayPress(Visual visual, string done)
        {
            CheckRun.IsTrue(AppInspector.Get(window.Application!).Perform(visual.GetNodeRef(), SemanticActions.Press, default));
            await IsDone(run, form, done);
        }
    }

    private static async Task ShowsADialog(CheckRun run, Window window, DocumentForm form)
    {
        await run.Until(() => form.Dialog?.IsOpen == true && window.Layers is [{ IsModal: true }], "The menus are closed, and the dialog is open");
        await run.Settle();
        await run.ShowsItsScene(window);
    }

    private static async Task ShowsAToast(CheckRun run, Window window, DocumentForm form)
    {
        await run.Until(() => form.Toast?.IsOpen == true && window.Layers is [{ IsPassive: true }], "The dialog is closed, and the toast is open");
        await run.Settle();
        await run.ShowsItsScene(window);
    }

    private static async Task IsDone(CheckRun run, DocumentForm form, string done)
    {
        if (done.Length > 0)
        {
            await run.Until(() => form.Done.Length > 0, $"The user has {done}");
        }

        CheckRun.AreEqual(done, form.TakeDone());
    }

    private static async Task IsClosed(CheckRun run, Window window)
    {
        await run.Until(() => window.Layers.Count == 0, "Nothing floats any more");
        await run.ShowsItsScene(window);
    }

    /// <summary>Finds a button by its text, in what floats.</summary>
    private static Button Find(Window window, string text)
    {
        return window.Layers.Select(layer => FindIn(layer)).FirstOrDefault(static button => button is not null) ?? throw new CheckFailedException($"There is no button {text}.");

        Button? FindIn(Visual visual)
        {
            if (visual is Button { Content: TextBlock label } button && label.Text == text)
            {
                return button;
            }

            foreach (var child in visual.UntrackedChildren)
            {
                if (FindIn(child) is { } found)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
