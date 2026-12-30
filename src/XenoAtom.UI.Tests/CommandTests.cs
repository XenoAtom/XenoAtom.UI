// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;
using static XenoAtom.UI.Tests.HotReloadTests;

namespace XenoAtom.UI.Tests;

/// <summary>Commands and their keys.</summary>
[TestClass]
public sealed class CommandTests
{
    [TestMethod]
    [DataRow(KeyboardStyle.Windows, "Ctrl+Shift+S", "Win+Alt+Del", "Ctrl+K, S", "Ctrl++", "PgUp", "Left")]
    [DataRow(KeyboardStyle.Linux, "Ctrl+Shift+S", "Super+Alt+Del", "Ctrl+K, S", "Ctrl++", "PgUp", "Left")]
    [DataRow(KeyboardStyle.Mac, "⇧⌘S", "⌥⌘⌦", "⌘K S", "⌘+", "⇞", "←")]
    public void Keys_AreWrittenAsTheSystemDoes(KeyboardStyle style, string save, string delete, string sequence, string plus, string page, string left)
    {
        Assert.AreEqual(save, KeyGesture.Primary(Key.S, KeyModifiers.Shift).ToString(style));
        Assert.AreEqual(delete, new KeyGesture(Key.Delete, KeyModifiers.System | KeyModifiers.Alt).ToString(style));
        Assert.AreEqual(sequence, KeyGesture.Primary(Key.K).Then(new KeyGesture(Key.S)).ToString(style));
        Assert.AreEqual(plus, KeyGesture.Primary(Key.Plus).ToString(style));
        Assert.AreEqual(page, new KeyGesture(Key.PageUp).ToString(style));
        Assert.AreEqual(left, new KeyGesture(Key.Left).ToString(style));
        Assert.AreEqual("", default(KeySequence).ToString(style));
    }

    [TestMethod]
    public void EachKey_HasAName()
    {
        foreach (var style in Enum.GetValues<KeyboardStyle>())
        {
            var names = Enum.GetValues<Key>().Where(static key => key != Key.None).Select(key => new KeyGesture(key).ToString(style)).ToArray();
            CollectionAssert.AllItemsAreUnique(names);
            Assert.IsFalse(names.Contains(""));
        }
    }

    [TestMethod]
    public void WrongGesture_IsRefused()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new KeyGesture(Key.None));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new KeyGesture(Key.S, (KeyModifiers)1024));
        Assert.ThrowsExactly<ArgumentException>(static () => KeyGesture.Primary(Key.K).Then(default));
    }

    // An American, a German, a French and a Russian keyboard: the key by its print, and by its place.
    [TestMethod]
    [DataRow(Key.S, PhysicalKey.S, KeyModifiers.None, "Save")]
    [DataRow(Key.Z, PhysicalKey.Z, KeyModifiers.None, "Undo")]
    [DataRow(Key.Z, PhysicalKey.Y, KeyModifiers.None, "Undo")]
    [DataRow(Key.Y, PhysicalKey.Z, KeyModifiers.None, "")]
    [DataRow(Key.None, PhysicalKey.S, KeyModifiers.None, "Save")]
    [DataRow(Key.None, PhysicalKey.Z, KeyModifiers.None, "Undo")]
    [DataRow(Key.None, PhysicalKey.D1, KeyModifiers.None, "First")]
    [DataRow(Key.Q, PhysicalKey.A, KeyModifiers.None, "")]
    [DataRow(Key.None, PhysicalKey.Semicolon, KeyModifiers.None, "")]
    [DataRow(Key.Equal, PhysicalKey.Equal, KeyModifiers.Shift, "Larger")]
    [DataRow(Key.Equal, PhysicalKey.Equal, KeyModifiers.None, "Larger")]
    [DataRow(Key.Plus, PhysicalKey.BracketRight, KeyModifiers.None, "Larger")]
    [DataRow(Key.Plus, PhysicalKey.NumPadAdd, KeyModifiers.None, "Larger")]
    [DataRow(Key.S, PhysicalKey.S, KeyModifiers.Shift, "")]
    [DataRow(Key.S, PhysicalKey.S, KeyModifiers.Alt, "")]
    [DataRow(Key.S, PhysicalKey.S, KeyModifiers.AltGr, "")]
    public void KeysOfKeyboards_FindTheirCommands(Key key, PhysicalKey place, KeyModifiers more, string expected)
    {
        foreach (var (style, primary, other) in new[] { (KeyboardStyle.Windows, KeyModifiers.Control, KeyModifiers.System), (KeyboardStyle.Mac, KeyModifiers.System, KeyModifiers.Control) })
        {
            var log = "";
            using var app = Show(new VStack(), style);
            foreach (var (text, wanted) in new[] { ("Save", Key.S), ("Undo", Key.Z), ("First", Key.D1), ("Larger", Key.Plus), ("Colon", Key.Semicolon) })
            {
                app.Window.Commands.Add(new Command(text, () => log += text) { Gesture = KeyGesture.Primary(wanted) });
            }

            Press(app, key, primary | more, place);
            Assert.AreEqual(expected, log, $"{style}");
            Press(app, key, other | more, place);
            Press(app, key, more, place);
            Assert.AreEqual(expected, log, $"{style}");
        }
    }

    [TestMethod]
    public void Key_GoesToTheInnerCommandFirst()
    {
        var log = "";
        var button = new Button("Go").Commands(Log("inner", Key.I));
        var panel = new VStack(button).Commands(Log("panel", Key.I), Log("panel 2", Key.P));
        using var app = Show(panel);
        app.Window.Commands.Add(Log("window", Key.P));
        app.Window.Commands.Add(Log("window 2", Key.W));
        app.Application.Commands.Add(Log("app", Key.W));
        app.Application.Commands.Add(Log("app 2", Key.A));
        button.Focus();
        foreach (var key in new[] { Key.I, Key.P, Key.W, Key.A, Key.B })
        {
            app.PressKey(key, KeyModifiers.Control);
        }

        Assert.AreEqual("inner panel 2 window 2 app 2 ", log);
        CollectionAssert.AreEqual(new[] { "inner", "panel", "panel 2", "window", "window 2", "app", "app 2" }, app.Window.GetCommands().Select(static command => command.Text).ToArray());

        Command Log(string text, Key key) => new(text, () => log += $"{text} ") { Gesture = KeyGesture.Primary(key) };
    }

    [TestMethod]
    public void Dialog_KeepsTheCommandsBehindIt()
    {
        var log = "";
        using var app = Show(new Button("Go"));
        app.Window.Commands.Add(new Command("window", () => log += "window ") { Gesture = KeyGesture.Primary(Key.W) });
        app.Application.Commands.Add(new Command("app", () => log += "app ") { Gesture = KeyGesture.Primary(Key.A) });
        var layer = new Layer { IsModal = true, Content = new Button("Yes").Commands(new Command("yes", () => log += "yes ") { Gesture = KeyGesture.Primary(Key.Y) }) };
        layer.Open(app.Window.Content!);
        app.Turn();
        foreach (var key in new[] { Key.W, Key.A, Key.Y })
        {
            app.PressKey(key, KeyModifiers.Control);
        }

        Assert.AreEqual("yes ", log);
        Assert.HasCount(1, app.Window.GetCommands());
        layer.Close();
        app.PressKey(Key.A, KeyModifiers.Control);
        Assert.AreEqual("yes app ", log);
    }

    [TestMethod]
    public void TwoCommandsWithTheSameKeys_AreAnErrorThatNamesBoth()
    {
        using var app = Show(new VStack());
        var commands = app.Window.Commands;
        commands.Add(New("Save", KeyGesture.Primary(Key.S)));
        commands.Add(New("Find", KeyGesture.Primary(Key.K).Then(new KeyGesture(Key.F))));
        commands.Add(New("Files", KeyGesture.Primary(Key.K).Then(KeyGesture.Primary(Key.F))));
        commands.Add(New("Larger", KeyGesture.Primary(Key.Plus)));
        commands.Add(New("None", default));
        commands.Add(New("None", default));
        foreach (var (name, keys, other) in new (string, KeySequence, string)[]
        {
            ("Store", KeyGesture.Primary(Key.S), "Save"),
            ("On Windows", new KeyGesture(Key.S, KeyModifiers.Control), "Save"),
            ("On a Mac", new KeyGesture(Key.S, KeyModifiers.System), "Save"),
            ("Begins", KeyGesture.Primary(Key.K), "Find"),
            ("Goes on", KeyGesture.Primary(Key.S).Then(new KeyGesture(Key.F)), "Save"),
            ("Twice", KeyGesture.Primary(Key.K).Then(new KeyGesture(Key.F)), "Find"),
            ("Equal", KeyGesture.Primary(Key.Equal), "Larger"),
        })
        {
            var error = Assert.ThrowsExactly<ArgumentException>(() => commands.Add(New(name, keys)));
            StringAssert.Contains(error.Message, $"\"{name}\"");
            StringAssert.Contains(error.Message, $"\"{other}\"");
        }

        Assert.HasCount(6, commands);
        Assert.ThrowsExactly<ArgumentException>(() => commands.Add(commands[4]));

        static Command New(string text, KeySequence keys) => new(text, static () => { }) { Gesture = keys };
    }

    [TestMethod]
    public void Sequence_NeedsBothKeys()
    {
        var log = "";
        var field = new Field(text => log += $"'{text}' ");
        using var app = Show(new VStack(field, new Button("Other")));
        app.Window.Commands.Add(new Command("Save all", () => log += "all ") { Gesture = KeyGesture.Primary(Key.K).Then(new KeyGesture(Key.S)) });
        app.Application.Commands.Add(new Command("Keys", () => log += "keys ") { Gesture = KeyGesture.Primary(Key.K).Then(KeyGesture.Primary(Key.K)) });
        field.Focus();

        // The letter is a part of the command, and no text.
        Type(app, Key.S, "s");
        Begin();
        Type(app, Key.S, "s");
        Type(app, Key.S, "s");
        Assert.AreEqual("'s' all 's' ", log);
        log = "";

        // Shift alone does not end it.
        Begin();
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, PhysicalKey = PhysicalKey.ControlLeft, Modifiers = KeyModifiers.Control });
        Begin();
        Assert.AreEqual("keys ", log);
        log = "";

        // Another key ends it and does nothing else.
        Begin();
        Type(app, Key.X, "x");
        Type(app, Key.S, "s");
        Assert.AreEqual("'s' ", log);
        Begin();
        app.PressKey(Key.Escape);
        Assert.AreSame(field, app.Window.FocusedVisual);
        Type(app, Key.S, "s");
        Assert.AreEqual("'s' 's' ", log);
        log = "";

        // So does a click, and another control with the keyboard.
        Begin();
        app.Find(Role.Button).Click();
        Type(app, Key.S, "s");
        Begin();
        field.Focus();
        Type(app, Key.S, "s");
        Assert.AreEqual("'s' ", log);

        void Begin() => app.PressKey(Key.K, KeyModifiers.Control);
    }

    [TestMethod]
    public void LetterAlone_IsNoCommandInAField()
    {
        var log = "";
        var field = new Field(text => log += $"'{text}' ");
        var button = new Button("Other");
        using var app = Show(new VStack(field, button));
        foreach (var (name, gesture) in new[] { ("n", new KeyGesture(Key.N)), ("N", new KeyGesture(Key.N, KeyModifiers.Shift)), ("space", new KeyGesture(Key.Space, KeyModifiers.Shift)), ("f5", new KeyGesture(Key.F5)) })
        {
            app.Window.Commands.Add(new Command(name, () => log += $"{name} ") { Gesture = gesture });
        }

        field.Focus();
        Type(app, Key.N, "n");
        app.PressKey(Key.N, KeyModifiers.Shift);
        app.PressKey(Key.F5);
        Assert.AreEqual("'n' f5 ", log);
        button.Focus();
        Type(app, Key.N, "n");
        app.PressKey(Key.N, KeyModifiers.Shift);
        Assert.AreEqual("'n' f5 n N ", log);
    }

    [TestMethod]
    public void CommandThatIsOff_KeepsItsKeyFromTheOthers()
    {
        var log = "";
        var isOn = new State<bool>(true);
        var button = new Button("Go").Commands(new Command("inner", () => log += "inner ") { Gesture = new KeyGesture(Key.Escape), CanExecute = () => isOn.Value });
        using var app = Show(new VStack(button));
        app.Window.Commands.Add(new Command("window", () => log += "window ") { Gesture = new KeyGesture(Key.Escape) });
        app.Window.KeyDown += (_, ref e) => log += $"{e.Key} ";
        button.Focus();
        app.PressKey(Key.Escape);
        isOn.Value = false;
        app.PressKey(Key.Escape);
        Assert.AreEqual("inner Escape ", log);

        // The key still does what it does without a command.
        var layer = new Layer { IsDismissedOutside = true, Content = new Probe(10, 10) };
        layer.Open(button);
        app.Turn();
        app.PressKey(Key.Escape);
        Assert.IsEmpty(app.Window.Layers);
    }

    [TestMethod]
    public void KeyThatIsHeldDown_RunsOnlyWhatIsMadeForIt()
    {
        var log = "";
        using var app = Show(new VStack());
        app.Window.Commands.Add(new Command("save", () => log += "save ") { Gesture = KeyGesture.Primary(Key.S) });
        app.Window.Commands.Add(new Command("move", () => log += "move ") { Gesture = KeyGesture.Primary(Key.M), IsRepeatable = true });
        foreach (var key in new[] { Key.S, Key.M })
        {
            for (var i = 0; i < 3; i++)
            {
                app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = key, Modifiers = KeyModifiers.Control, IsRepeat = i > 0 });
            }
        }

        Assert.AreEqual("save move move move ", log);
    }

    [TestMethod]
    public void Button_HasTextAndStateOfItsCommand()
    {
        var count = 0;
        var isChanged = new State<bool>(false);
        var command = new Command("Save", () => count++) { CanExecute = () => isChanged.Value };
        using var app = Show(new Button(command));
        Assert.AreEqual("Window \"Test\"\n  Button \"Save\" (Disabled)", app.Window.GetSemanticTree().ToString());
        isChanged.Value = true;
        command.Text = "Save all";
        app.Turn();
        Assert.AreEqual("Window \"Test\"\n  Button \"Save all\"", app.Window.GetSemanticTree().ToString());
        app.Find(Role.Button).Click();
        Assert.AreEqual(1, count);
    }

    [TestMethod]
    public void CanExecute_IsAskedOnceMore()
    {
        // It is no bindable value, so nobody hears of the change.
        var (isAllowed, count) = (true, 0);
        var command = new Command("Go", () => count++) { CanExecute = () => isAllowed };
        using var app = Show(new Button(command));
        isAllowed = false;
        Assert.IsTrue(command.IsEnabled);
        app.Find(Role.Button).Click();
        Assert.IsFalse(command.Execute());
        Assert.AreEqual(0, count);
    }

    [TestMethod]
    public void CheckedCommand_FollowsItsValue()
    {
        var isOn = new State<bool>(false);
        var command = new Command("Wrap", () => isOn.Value = !isOn.Value) { CheckedWhen = () => isOn.Value };
        Assert.IsFalse(command.IsChecked);
        Assert.IsTrue(command.Execute());
        Assert.IsTrue(command.IsChecked);
        Assert.IsNull(new Command("Go", static () => { }).IsChecked);
    }

    [TestMethod]
    public void AsyncCommand_IsOffWhileItRuns()
    {
        var log = "";
        var end = new TaskCompletionSource();
        var command = new Command("Save", async () =>
        {
            log += "begin ";
            await end.Task;
            log += "end ";
        }) { Gesture = KeyGesture.Primary(Key.S) };
        var button = new Button(command);
        using var app = Show(button);
        app.Window.Commands.Add(command);
        app.PressKey(Key.S, KeyModifiers.Control);
        app.PressKey(Key.S, KeyModifiers.Control);
        app.Run(() => Assert.IsFalse(command.Execute()));
        Assert.IsTrue(command.IsRunning);
        Assert.IsFalse(command.IsEnabled);
        Assert.IsFalse(button.IsEnabled);
        Assert.AreEqual("begin ", log);
        end.SetResult();
        app.WaitUntil(() => !command.IsRunning);
        Assert.IsTrue(button.IsEnabled);
        Assert.AreEqual("begin end ", log);
    }

    [TestMethod]
    public void Cancel_StopsACommand()
    {
        var command = new Command("Wait", static context => Task.Delay(Timeout.Infinite, context.CancellationToken));
        using var app = Show(new Button(command));
        var errors = new List<Exception>();
        app.Application.Failed += errors.Add;
        app.Find(Role.Button).Click();
        Assert.IsTrue(command.IsRunning);
        command.Cancel();
        app.WaitUntil(() => !command.IsRunning);
        command.Cancel();
        Assert.IsEmpty(errors, "Nobody has failed.");
        app.Find(Role.Button).Click();
        Assert.IsTrue(command.IsRunning, "It runs again.");
        command.Cancel();
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void CommandThatFails_TellsTheApplication(bool isLate)
    {
        var end = new TaskCompletionSource();
        var command = new Command("Fail", async () =>
        {
            if (isLate)
            {
                await end.Task;
            }

            throw new InvalidOperationException("No disk.");
        });
        using var app = Show(new Button(command));
        var errors = new List<Exception>();
        app.Application.Failed += errors.Add;
        app.Find(Role.Button).Click();
        end.SetResult();
        app.WaitUntil(() => errors.Count > 0);
        Assert.AreEqual("No disk.", errors.Single().Message);
        Assert.IsFalse(command.IsRunning);
        Assert.IsTrue(command.IsEnabled);
    }

    [TestMethod]
    public void Command_KnowsWhetherAPersonHasRunIt()
    {
        var log = "";
        var command = new Command("Go", context => log += $"{(context.IsFromProgram ? "program" : "person")} {context.Source?.GetType().Name ?? "nobody"}, ") { Gesture = KeyGesture.Primary(Key.G) };
        var button = new Button(command);
        var other = new Button("Other").Click(() => command.Execute(button));
        var custom = new Button("Custom");
        custom.Clicked += (_, e) => command.Execute(e);
        using var app = Show(new VStack(button, other, custom));
        app.Window.Commands.Add(command);

        app.Find(Role.Button, "Go").Click();
        Take("person Button, ", "a click");
        app.PressKey(Key.G, KeyModifiers.Control);
        Take("person Button, ", "a shortcut");
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.G, Modifiers = KeyModifiers.Control, IsFromProgram = true });
        Take("program Button, ", "a shortcut of a program");
        app.Run(() => app.Inspector.Perform(button.GetNodeRef(), SemanticActions.Press, ActionOrigin.Agent));
        Take("program Button, ", "an action of an agent");
        app.Run(() => app.Inspector.Perform(button.GetNodeRef(), SemanticActions.Press, ActionOrigin.VouchedScreenReader(1)));
        Take("person Button, ", "a person with a screen reader");
        app.Find(Role.Button, "Other").Click();
        Take("program Button, ", "code in the click of a person");
        app.Find(Role.Button, "Custom").Click();
        Take("person Button, ", "a control that passes its event on");
        app.Run(() => command.Execute());
        Take("program nobody, ", "code");

        void Take(string expected, string what)
        {
            Assert.AreEqual(expected, log, what);
            log = "";
        }
    }

    [TestMethod]
    public void Shortcut_OfAPersonAnswersAQuestion()
    {
        SeenWatch? seen = null;
        var answers = "";
        var allow = new Command("Allow", () => answers += seen!.IsAnsweredByPerson(TimeSpan.Zero) ? "person " : "program ") { Gesture = KeyGesture.Primary(Key.Y) };
        using var app = Show(new Button(allow));
        app.Window.Commands.Add(allow);
        app.Activate();
        seen = app.Window.WatchSeen();
        app.Turn();
        app.Advance(TimeSpan.FromSeconds(2));
        app.PressKey(Key.Y, KeyModifiers.Control);
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.Y, Modifiers = KeyModifiers.Control, IsFromProgram = true });
        Assert.AreEqual("person program ", answers);
    }

    [TestMethod]
    public void Inspector_TellsTheCommands_ButNotThoseOfASecret()
    {
        var typed = new State<string>("1234");
        var secret = new Secret(() => typed.Value) { Width = 20, Height = 20 }.Commands(new Command("Show", static () => { }));
        var made = new Command("x", static () => { });
        made.Bind.Text.BindTo(new Computed<string>(() => $"Copy {typed.Value}"));
        using var app = Show(new VStack(secret));
        app.Window.Commands.Add(new Command("Save", static () => { }) { Gesture = KeyGesture.Primary(Key.S), Description = "To the disk", CanExecute = static () => false, Importance = CommandImportance.High });
        app.Window.Commands.Add(made);
        secret.Focus();
        app.Turn();
        var infos = app.Inspector.GetCommands(app.Window.GetNodeRef());
        Assert.AreEqual("Save", string.Join(", ", infos.Select(static info => info.Text)));
        Assert.AreEqual(
            new CommandInfo { Text = "Save", Gesture = "Ctrl+S", Description = "To the disk", IsEnabled = false, Importance = CommandImportance.High, Owner = app.Window.GetNodeRef() },
            infos.Single());
        Assert.HasCount(3, app.Window.GetCommands(), "A list in the app has all of them.");
        Assert.ThrowsExactly<ArgumentException>(() => app.Inspector.GetCommands(secret.GetNodeRef()));
        Assert.IsEmpty(app.Inspector.GetCommands(default));
    }

    [TestMethod]
    public void Inspector_HidesACommand_WhenALaterOneMakesItsTextASecret()
    {
        var (first, second, isSecond) = (new State<string>("public"), new State<string>("hunter1"), new State<bool>(false));
        var shared = new Computed<string>(() => isSecond.Value ? second.Value : first.Value);
        using var app = Show(new VStack(new Secret(() => shared.Value) { Width = 20, Height = 20 }));
        app.Run(() =>
        {
            // The secret visual has not run again yet, so nobody knows that it follows the second text now.
            isSecond.Value = true;
            var copy = new Command("x", static () => { });
            copy.Bind.Text.BindTo(second);
            var show = new Command("x", static () => { });
            show.Bind.Text.BindTo(new Computed<string>(() => $"Show {shared.Value}"));
            app.Window.Commands.Add(new Command("Save", static () => { }));
            app.Window.Commands.Add(copy);
            app.Window.Commands.Add(show);

            // The function of the last one runs here for the first time, after the text of the one before was read.
            Assert.AreEqual("Save", string.Join(", ", app.Inspector.GetCommands(app.Window.GetNodeRef()).Select(static info => info.Text)));
        });
    }

    [TestMethod]
    public void HotReload_ReplacesTheCommandsThatItAddsAgain()
    {
        var version = 1;
        using var app = new Reloaded(Create);
        HotReload.Watch(app.Application);
        var plugin = new Command("Plugin", static () => { }) { Gesture = KeyGesture.Primary(Key.P) };
        app.Application.Commands.Add(plugin);
        version = 2;
        Assert.IsTrue(app.Reload());
        Assert.AreEqual("Plugin, Quit 2, New 2", Names());
        version = -1;
        Assert.IsFalse(app.Reload());
        Assert.AreEqual("Plugin, Quit 2, New 2", Names());
        version = 3;
        Assert.IsTrue(app.Reload());
        Assert.AreEqual("Plugin, Quit 3, New 3", Names());

        string Names() => string.Join(", ", app.Application.Commands);

        Window Create()
        {
            var commands = Application.Current.Commands;
            commands.Add(new Command($"Quit {version}", static () => { }) { Gesture = KeyGesture.Primary(Key.Q) });
            commands.Add(new Command($"New {version}", static () => { }));
            return version > 0 ? new Window("Test") : throw new InvalidOperationException("Failed.");
        }
    }

    [TestMethod]
    [DataRow("layout")]
    [DataRow("same")]
    public void HotReload_ThatFailsLate_KeepsTheCommandsOfTheOldWindow(string failure)
    {
        var name = "Old";
        Visual content = new Button("Before");
        Window? shown = null;
        using var app = new Reloaded(() =>
        {
            Application.Current.Commands.Add(new Command(name, static () => { }) { Gesture = KeyGesture.Primary(Key.Q) });
            return shown = failure == "same" && shown is not null ? shown : new Window("Test") { Content = content };
        });
        HotReload.Watch(app.Application);
        (name, content) = ("New", new Broken());
        for (var i = 0; i < 2; i++)
        {
            Assert.IsFalse(app.Reload());
            Assert.AreEqual("Old", string.Join(", ", app.Application.Commands));
        }

        // The next one is right again, and takes the place of the old one.
        (failure, content) = ("", new Button("After"));
        Assert.IsTrue(app.Reload());
        Assert.AreEqual("New", string.Join(", ", app.Application.Commands));
    }

    [TestMethod]
    [DoNotParallelize] // It counts allocations.
    public void KeysOfCommands_AllocateNothing()
    {
        var count = 0;
        using var app = Show(new Button("Go").Commands(new Command("Go", _ => count++) { Gesture = KeyGesture.Primary(Key.G) }));
        app.Window.Commands.Add(new Command("Other", static () => { }) { Gesture = KeyGesture.Primary(Key.O).Then(new KeyGesture(Key.O)) });
        app.Window.Content!.Focus();
        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.PressKey(Key.G, KeyModifiers.Control);
            app.PressKey(Key.X, KeyModifiers.Control);
            app.PressKey(Key.O, KeyModifiers.Control);
            app.PressKey(Key.X);
        }));
        Assert.IsGreaterThan(0, count);
    }

    private static TestApplication Show(Visual content, KeyboardStyle style = KeyboardStyle.Windows)
        => new(() => new Window("Test") { Width = 300, Height = 200, Content = content }, new TestOptions { KeyboardStyle = style });

    private static void Press(TestApplication app, Key key, KeyModifiers modifiers, PhysicalKey place)
    {
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = key, PhysicalKey = place, Modifiers = modifiers });
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = key, PhysicalKey = place, Modifiers = modifiers });
    }

    /// <summary>Does what a window system does for a letter: the key, its text, and the key again.</summary>
    private static void Type(TestApplication app, Key key, string text)
    {
        app.Send(new InputEvent { Kind = InputEventKind.KeyDown, Key = key });
        app.Run(() => app.Window.HandleText(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = text }));
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = key });
    }

    private sealed class Field(Action<string> typed) : Visual
    {
        protected internal override bool IsFocusable => true;

        protected internal override bool IsTextTarget => true;

        protected internal override void OnTextInput(in TextInputEvent e) => typed(e.Text);
    }

    private sealed class Broken : Visual
    {
        protected override SizeHints OnMeasure(Rendering.MeasureContext context) => throw new InvalidOperationException("It cannot measure.");
    }

    private sealed class Secret(Func<string> getValue) : Visual
    {
        protected internal override bool IsFocusable => true;

        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret) = (Role.PasswordBox, true);

        protected override void OnRender(Rendering.DrawContext context) => context.Fill(context.Bounds, getValue().Length > 3 ? ThemeColor.Accent : ThemeColor.Signal);
    }
}
