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
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("text", KeysWrite), ("text-early", KeysWriteWhileTheAppIsBusy), ("text-held", AKeyThatIsHeldWrites), ("clipboard", ClipboardIsShared), ("text-popup", KeysWriteIntoAPopup), ("input-method", InputMethodWrites), ("text-area", SelectsOverTexts), ("text-lines", WritesSeveralLines)];

    /// <summary>A field for several lines grows while somebody writes, and Tab leaves it.</summary>
    private static void WritesSeveralLines(CheckOptions options)
    {
        var (text, committed) = (new State<string>(""), 0);
        var (area, below) = (new TextArea { MinRows = 2, MaxRows = 4 }.Text(text).OnCommitted(_ => committed++), new TextBox());
        CheckRun.Start(options, () => new Window("Lines") { Width = 400, Height = 300, Content = new Form(new Field("Notes", area), new Field("Next", below)) { Padding = new InsetsF64(20) } }, async (run, window) =>
        {
            await run.ShowsItsScene(window);
            if (!run.User.CanActivate)
            {
                text.Value = "1\n2\n3";
                await run.ShowsItsScene(window);
                return;
            }

            window.Activate();
            await run.Until(() => window.IsActive);
            var height = area.Size.Height;
            var place = area.GetPositionInWindow();
            run.User.Click(window, new PointF64(place.X + 30, place.Y + 30));
            await run.Until(() => area.IsFocused);
            foreach (var key in new[] { Key.A, Key.Enter, Key.B, Key.Enter, Key.C })
            {
                run.User.Type(key);
            }

            await run.Until(() => text.Value == "a\nb\nc");
            await run.ShowsItsScene(window);
            CheckRun.IsTrue(area.Size.Height > height);
            run.User.Type(Key.Enter);
            run.User.Type(Key.Enter);
            run.User.Type(Key.Enter);
            await run.Until(() => area.ScrollPart.Offset.Y > 0);
            await run.ShowsItsScene(window);
            run.User.Type(Key.Z, KeyModifiers.Control);
            run.User.Type(Key.A, KeyModifiers.Control);
            run.User.Type(Key.C, KeyModifiers.Control);
            await run.Settle();
            CheckRun.AreEqual(text.Value, run.User.Clipboard);
            CheckRun.AreEqual(0, committed);
            run.User.Type(Key.Tab);
            await run.Until(() => below.IsFocused && committed == 1);
            await run.ShowsItsScene(window);
        });
    }

    /// <summary>Drags from the middle of one text to the middle of another, and another program gets the copy.</summary>
    private static void SelectsOverTexts(CheckOptions options)
    {
        var (title, last) = (new TextBlock("The title of the page"), new TextBlock("And the last line"));
        var link = new Paragraph("Read ", new ParagraphRun("the guide") { Link = new Uri("https://nobody.example/") }, " first");
        var table = new Grid { ColumnSpacing = 24 }
            .Columns(Track.Auto, Track.Auto)
            .Cell(0, 0, new TextBlock("Bass"))
            .Cell(0, 1, new TextBlock("80 Hz"))
            .Cell(1, 0, new TextBlock("Treble"))
            .Cell(1, 1, new TextBlock("8 kHz"));
        var area = new TextSelectionArea(new VStack(title, link, new Button("Not this"), table, last) { Spacing = 12, Padding = new InsetsF64(20) });
        CheckRun.Start(options, () => new Window("Texts") { Width = 400, Height = 300, Content = area }, async (run, window) =>
        {
            await run.ShowsItsScene(window);
            if (!run.User.CanActivate)
            {
                return;
            }

            window.Activate();
            await run.Until(() => window.IsActive);
            await Drag(run, window, title, last);
            var text = area.GetSelectedText();
            CheckRun.IsTrue(text.EndsWith("\nRead the guide first\nBass\t80 Hz\nTreble\t8 kHz\n" + text[(text.LastIndexOf('\n') + 1)..], StringComparison.Ordinal));
            await run.ShowsItsScene(window);
            run.User.Type(Key.C, KeyModifiers.Control);
            await run.Settle();
            CheckRun.AreEqual(text, run.User.Clipboard);

            // The other way, and all of it with the keys.
            run.User.Type(Key.Escape);
            await run.Until(() => area.GetSelectedText().Length == 0);
            await Drag(run, window, last, title);
            CheckRun.AreEqual(text, area.GetSelectedText());
            run.User.Type(Key.A, KeyModifiers.Control);
            await run.Until(() => area.GetSelectedText().StartsWith("The title", StringComparison.Ordinal));
            run.User.Type(Key.C, KeyModifiers.Control);
            await run.Settle();
            CheckRun.AreEqual("The title of the page\nRead the guide first\nBass\t80 Hz\nTreble\t8 kHz\nAnd the last line", run.User.Clipboard);
        });

        static async Task Drag(CheckRun run, Window window, Visual from, Visual to)
        {
            var (start, end) = (GetMiddle(from), GetMiddle(to));
            run.User.Move(window, start);
            run.User.Press(PointerButton.Left);
            for (var i = 1; i <= 5; i++)
            {
                run.User.Move(window, new PointF64(start.X + ((end.X - start.X) * i / 5), start.Y + ((end.Y - start.Y) * i / 5)));
            }

            run.User.Release(PointerButton.Left);
            await run.Settle();
        }

        static PointF64 GetMiddle(Visual visual) => visual.GetPositionInWindow() is var place ? new PointF64(place.X + (visual.Size.Width / 2), place.Y + (visual.Size.Height / 2)) : default;
    }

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

    // Somebody goes to a field and writes at once, and the app does something else meanwhile. The window thread hears only later that the field takes text.
    private static void KeysWriteWhileTheAppIsBusy(CheckOptions options)
    {
        var (first, second) = (new TextBox(), new TextBox());
        var button = new Button("Before");
        CheckRun.Start(options, () => new Window("Early") { Size = new SizeF64(320, 200), Content = new VStack(button, first, second).Spacing(12).Margin(20) }, async (run, window) =>
        {
            await Activate(run, window);
            button.Focus();
            await run.Until(() => button.IsFocused);
            await run.Settle();

            // The script runs on the UI thread, so nothing is answered before it waits.
            run.User.Type(Key.Tab);
            Write(run);
            await Has(run, first, "asd");
            CheckRun.AreEqual(3, Missed(run, window));

            // The same after a click, from a place that takes no text.
            button.Focus();
            await run.Until(() => button.IsFocused);
            await run.Settle();
            run.User.Click(second);
            Write(run);
            await Has(run, second, "asd");
            CheckRun.AreEqual(6, Missed(run, window));

            // Now the window system writes the text itself, and nothing comes twice.
            await run.Settle();
            run.User.Type(Key.D);
            await Has(run, second, "asdd");
            CheckRun.AreEqual(6, Missed(run, window));
            CheckRun.AreEqual("asd", first.Text);
            await run.ShowsItsScene(window);
        });

        static void Write(CheckRun run)
        {
            foreach (var key in (Key[])[Key.A, Key.S, Key.D])
            {
                run.User.Type(key);
            }

            Thread.Sleep(300);
        }

        static int Missed(CheckRun run, Window window) => run.Platform.Get(window).Inputs.Count(static input => input.MissedCharacter.Value != 0);
    }

    // The key goes down before the window takes text, and repeats long after it. With Wayland SDL repeats it without its text.
    private static void AKeyThatIsHeldWrites(CheckOptions options)
    {
        var (button, box) = (new Button("Before"), new TextBox());
        CheckRun.Start(options, () => CreateWindow(button, box), async (run, window) =>
        {
            await Activate(run, window);
            button.Focus();
            await run.Until(() => button.IsFocused);
            await run.Settle();
            run.User.Type(Key.Tab);
            run.User.Hold(Key.A, isDown: true);
            try
            {
                await run.Until(() => box.Text.Length >= 8);
            }
            finally
            {
                run.User.Hold(Key.A, isDown: false);
            }

            await run.Settle();
            var keys = run.Platform.Get(window).Inputs.Count(static input => input is { Kind: InputEventKind.KeyDown, Key: Key.A });
            CheckRun.AreEqual(new string('a', keys), box.Text);
        });
    }

    // The popup is a window of its own, and the owner keeps the keyboard. eng/windows/with-ibus.sh runs this with an input method for Chinese too.
    private static void KeysWriteIntoAPopup(CheckOptions options)
    {
        var (button, field) = (new Button("Open"), new TextBox().Width(200));
        var popup = new Popup(new VStack(new TextBlock("Name"), field, new Button("Ok")).Spacing(12)) { TakesKeyboard = true };
        button.Click(() => popup.Open(button));
        CheckRun.Start(options, () => new Window("Popup") { Width = 240, Height = 100, Content = new VStack(button).Margin(12) }, async (run, window) =>
        {
            await Activate(run, window);
            run.User.Click(button);
            await run.Until(() => field.IsFocused && window.Layers is [var opened] && run.Platform.Get(opened) is { Frames: > 0 });
            await run.Settle();
            var layer = window.Layers[0];
            await KnowsThePlace(run, field);
            var place = field.GetPositionInWindow();
            CheckRun.IsTrue(place.Y > window.Size.Height);
            CheckRun.IsTrue(RectF64.FromSize(place.X, place.Y, field.Size.Width, field.Size.Height).Contains(run.Platform.Get(window).TextRequest!.Value.Area));
            if (Environment.GetEnvironmentVariable("CHECK_INPUT_METHOD") == "pinyin")
            {
                for (var i = 0; !field.Editor.IsComposing; i++)
                {
                    CheckRun.IsTrue(i < 40);
                    await Write(run, field, Key.A);
                    await Task.Delay(250);
                }

                // The app selects all, so the text in work ends. What the input method still says about it is for nobody.
                field.SelectAll();
                await run.Settle();
                CheckRun.IsTrue(!field.Editor.IsComposing);
                field.Text = "";
                await Write(run, field, Key.N, Key.I, Key.H, Key.A, Key.O);
                run.User.Type(Key.Space);
                await Has(run, field, "\u4F60\u597D");
            }
            else
            {
                await Write(run, field, Key.A, Key.B);
                await Has(run, field, "ab");
            }

            CheckRun.IsTrue(run.Platform.Get(layer)!.Texts.IsEmpty);
            CheckRun.IsTrue(!run.Platform.Get(layer)!.Inputs.Any(static input => input.Kind is InputEventKind.KeyDown or InputEventKind.KeyUp));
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
            run.User.Click(PointerButton.Right);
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

    private static Window CreateWindow(Visual first, Visual second) => new("Text")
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
