// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>Text that a person writes into a field, through the window system and its input method.</summary>
internal static class TextChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("text", KeysWrite), ("input-method", InputMethodWrites)];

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

            await run.Until(() => first.Text == "ab d");
            await run.ShowsItsScene(window);
            run.User.Type(Key.Tab);
            run.User.Type(Key.E);
            await run.Until(() => second.Text == "e");
            CheckRun.AreEqual("ab d", first.Text);
        });
    }

    // eng/windows/with-ibus.sh runs this with Anthy, an input method for Japanese.
    private static void InputMethodWrites(CheckOptions options)
    {
        if (Environment.GetEnvironmentVariable("CHECK_INPUT_METHOD") != "anthy")
        {
            throw new CheckSkippedException("CHECK_INPUT_METHOD does not say that Anthy runs.");
        }

        var committed = 0;
        var (first, second) = (new TextBox().OnCommitted(_ => committed++), new TextBox());
        CheckRun.Start(options, () => CreateWindow(first, second), async (run, window) =>
        {
            await Activate(run, window);
            run.User.Click(first);
            await run.Until(() => first.IsFocused);
            await run.Settle();
            // Anthy reads its dictionaries when the window gets the keyboard, and lets all keys through meanwhile.
            for (var i = 0; !first.Editor.IsComposing; i++)
            {
                CheckRun.IsTrue(i < 40);
                await Write(run, first, Key.A);
                await Task.Delay(250);
            }

            run.User.Type(Key.Escape);
            await run.Until(() => !first.Editor.IsComposing);
            first.Text = "";

            // The text in work is in the field, and not in its value.
            await Write(run, first, Key.N, Key.I, Key.H, Key.O, Key.N, Key.G, Key.O);
            await run.Until(() => first.Editor.Composition == "にほんご");
            CheckRun.AreEqual("", first.Text);
            await run.ShowsItsScene(window);

            // The space bar chooses, and Enter confirms. The field does not get to know this Enter.
            run.User.Type(Key.Space);
            await run.Until(() => first.Editor.Composition == "日本語");
            await run.ShowsItsScene(window);
            run.User.Type(Key.Enter);
            await run.Until(() => first.Text == "日本語");
            await run.Settle();
            CheckRun.AreEqual(0, committed);
            run.User.Type(Key.Enter);
            await run.Until(() => committed == 1);

            // A press into the other field ends the text in work without a result. What the input method still says is for nobody.
            await Write(run, first, Key.K, Key.A);
            await run.Until(() => first.Editor.Composition == "か");
            run.User.Click(second);
            await run.Until(() => second.IsFocused);
            await run.Settle();
            CheckRun.IsTrue(!first.Editor.IsComposing);
            CheckRun.AreEqual(("日本語", ""), (first.Text, second.Text));
            await Write(run, second, Key.M, Key.I);
            await run.Until(() => second.Editor.Composition == "み");
            run.User.Type(Key.Enter);
            await run.Until(() => second.Text == "み");
            CheckRun.AreEqual("日本語", first.Text);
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

    private static async Task Write(CheckRun run, TextBox box, params Key[] keys)
    {
        foreach (var key in keys)
        {
            // As fast as a person at most: the input method answers each key by a message.
            var version = box.Editor.Version;
            run.User.Type(key);
            await run.Until(() => box.Editor.Version != version);
        }
    }
}
