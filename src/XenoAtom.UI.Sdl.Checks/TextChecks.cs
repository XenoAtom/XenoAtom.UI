// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>Text that a person writes into a field, through the window system and its input method.</summary>
internal static class TextChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("text", KeysWrite), ("clipboard", ClipboardIsShared), ("input-method", InputMethodWrites)];

    private static void KeysWrite(CheckOptions options)
    {
        var (first, second) = (new TextBox().Placeholder("Name"), new TextBox());
        CheckRun.Start(options, () => CreateWindow(first, second), async (run, window) =>
        {
            await Activate(run, window);
            run.User.Click(first);
            await run.Until(() => first.IsFocused);
            await run.Settle();
            foreach (var key in (Key[])[Key.A, Key.B, Key.Space, Key.C, Key.Backspace, Key.D])
            {
                run.User.Type(key);
            }

            await Has(run, first, "ab d");
            await run.ShowsItsScene(window);
            run.User.Type(Key.Tab);
            run.User.Type(Key.E);
            await Has(run, second, "e");
            CheckRun.AreEqual("ab d", first.Text);
        });
    }

    // Another program takes what the field has copied, and the other way around.
    private static void ClipboardIsShared(CheckOptions options)
    {
        var (first, second) = (new TextBox().Text("Gr\u00FC\u00DFe \u4F60\u597D"), new TextBox());
        CheckRun.Start(options, () => CreateWindow(first, second), async (run, window) =>
        {
            await Activate(run, window);
            run.User.Click(first);
            await run.Until(() => first.IsFocused);
            await run.Settle();
            run.User.Type(Key.A, KeyModifiers.Control);
            run.User.Type(Key.C, KeyModifiers.Control);
            await run.Until(() => first.Editor.Selection.Length == first.Text.Length);
            await run.Settle();
            CheckRun.AreEqual(first.Text, run.User.Clipboard);

            // From this program to itself.
            run.User.Type(Key.Tab);
            run.User.Type(Key.V, KeyModifiers.Control);
            await Has(run, second, first.Text);

            run.User.Clipboard = "from outside";
            run.User.Type(Key.A, KeyModifiers.Control);
            run.User.Type(Key.V, KeyModifiers.Control);
            await Has(run, second, "from outside");
            run.User.Type(Key.Z, KeyModifiers.Control);
            await Has(run, second, first.Text);

            // The menu of the right button is a window of its own.
            run.User.Move(window, RealUser.GetCenter(second));
            run.User.Press(PointerButton.Right);
            run.User.Release(PointerButton.Right);
            await run.Until(() => window.FocusedVisual is Menu or MenuItem);
            await run.Settle();
            run.User.Type(Key.Escape);
            await run.Until(() => second.IsFocused);
        });
    }

    // eng/windows/with-ibus.sh runs this with an input method for Chinese.
    private static void InputMethodWrites(CheckOptions options)
    {
        if (Environment.GetEnvironmentVariable("CHECK_INPUT_METHOD") != "pinyin")
        {
            throw new CheckSkippedException("CHECK_INPUT_METHOD does not say that Pinyin runs.");
        }

        var committed = 0;
        var (first, second) = (new TextBox().OnCommitted(_ => committed++), new TextBox());
        CheckRun.Start(options, () => CreateWindow(first, second), async (run, window) =>
        {
            await Activate(run, window);
            run.User.Click(first);
            await run.Until(() => first.IsFocused);
            await run.Settle();

            // It reads its dictionaries when the window gets the keyboard, and lets all keys through meanwhile.
            for (var i = 0; !first.Editor.IsComposing; i++)
            {
                CheckRun.IsTrue(i < 40);
                await Write(run, first, Key.A);
                await Task.Delay(250);
            }

            // Escape gives the text up. An older IBus does not say so, and the next key shows it.
            run.User.Type(Key.Escape);
            run.User.Type(Key.Home);
            await run.Until(() => !first.Editor.IsComposing && first.Editor.Selection == new EditorSelection(0));
            CheckRun.IsTrue(first.IsFocused);
            first.Text = "";

            // The text in work is in the field, and not in its value.
            await Write(run, first, Key.N, Key.I, Key.H, Key.A, Key.O);
            CheckRun.IsTrue(first.Editor.IsComposing);
            CheckRun.AreEqual("", first.Text);
            await run.ShowsItsScene(window);

            // The space bar takes the first candidate.
            run.User.Type(Key.Space);
            await Has(run, first, "\u4F60\u597D");
            CheckRun.IsTrue(!first.Editor.IsComposing);

            // Enter takes the letters as they are, and the field does not get to know this Enter. The next one is for the field.
            first.Text = "";
            await Write(run, first, Key.N, Key.I);
            run.User.Type(Key.Enter);
            await Has(run, first, "ni");
            await run.Settle();
            CheckRun.AreEqual(0, committed);
            run.User.Type(Key.Enter);
            await run.Until(() => committed == 1);

            // A press into the other field ends the text in work without a result. What the input method still says is for nobody.
            await Write(run, first, Key.H, Key.A, Key.O);
            run.User.Click(second);
            await run.Until(() => second.IsFocused);
            await run.Settle();
            CheckRun.IsTrue(!first.Editor.IsComposing);
            CheckRun.AreEqual(("ni", ""), (first.Text, second.Text));
            await Write(run, second, Key.N, Key.I, Key.H, Key.A, Key.O);
            run.User.Type(Key.Space);
            await Has(run, second, "\u4F60\u597D");
            CheckRun.AreEqual("ni", first.Text);
        });
    }

    private static Window CreateWindow(TextBox first, TextBox second) => new("Text")
    {
        Size = new SizeF64(320, 160),
        Content = new VStack(first, second).Spacing(12).Margin(20),
    };

    private static async Task Activate(CheckRun run, Window window)
    {
        if (!run.User.CanActivate)
        {
            throw new CheckSkippedException("The window cannot become active here.");
        }

        window.Activate();
        await run.Until(() => window.IsActive);
        await run.Settle();
    }

    /// <summary>Waits for a text, and says what is there instead.</summary>
    private static async Task Has(CheckRun run, TextBox box, string text)
    {
        try
        {
            await run.Until(() => box.Text == text);
        }
        catch (CheckFailedException)
        {
            throw new CheckFailedException($"The field has \"{box.Text}\" with \"{box.Editor.Composition}\" in work, and not \"{text}\".");
        }
    }

    private static async Task Write(CheckRun run, TextBox box, params Key[] keys)
    {
        foreach (var key in keys)
        {
            // As fast as a person at most: the input method answers each key by a message.
            var version = box.Editor.Version;
            await KnowsThePlace(run, box);
            run.User.Type(key);
            await run.Until(() => box.Editor.Version != version);
        }
    }

    /// <summary>
    /// Waits until the window system knows where the caret is now. Xlib asks the input method for this, and what the input method says about a letter during this
    /// question is only shown with its next message. A user can see a letter one key too late then, and a check that waits for it would wait for ever.
    /// </summary>
    private static Task KnowsThePlace(CheckRun run, TextBox box)
        => run.Until(() => run.Platform.Get(box.Window!).TextRequest is { Value: var told } && told == box.GetTextInput(), "the window system knows the place of the text");
}
