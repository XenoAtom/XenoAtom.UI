// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A field that needs a value says so quietly, and is an error only when somebody has had the chance to fill it in.</summary>
[TestClass]
public sealed class RequiredFieldTests
{
    private const string Missing = "This is required.", NoAddress = "Write an address with an @.";

    [TestMethod]
    public void RequiredField_KeepsTheContract() => ControlContract.Verify(
        static () => new Field("Name", new TextBox()) { IsRequired = true },
        new ContractOptions { Change = static field => ((Field)field).Help = ((Field)field).Help == "One" ? "Another" : "One" });

    [TestMethod]
    public void RequiredFields_LookLikeTimbre() => StateSheet.Capture(
        static () => new Form(
            new Field("Name", new TextBox()) { IsRequired = true, Help = "Other people see it" },
            new Field("E-mail", new TextBox { Text = "ada@example.com" }.Validate(CheckAddress)) { IsRequired = true },
            new Field("Phone", new TextBox()),
            new Field("Country", new Select<string?>((string?)null, "Austria", "Brazil") { Placeholder = "Choose one" }) { IsRequired = true }) { Width = 360 },
        new StateSheetOptions
        {
            Scale = 1,
            Densities = [Density.Regular],
            Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato],
            Skins = [Skin.Default, new DraftSkin()],
            States = [new("New", static (_, _) => { }), new("Checked", static (app, _) => app.Find<Form>().Visual.Check()), ControlState.Disabled],
        }).Verify();

    [TestMethod]
    public void ANewForm_IsQuiet_AndToolsKnowWhatIsRequired()
    {
        var (form, _, _) = CreateForm();
        using var app = TestApplication.Show(form);
        app.ExpectTree("""
            Window "Test"
              TextBox "Name" = "" (Required)
              TextBox "E-mail" = "" (Required)
              TextBox "Phone" = ""
            """);
        Assert.IsFalse(form.IsComplete);
    }

    [TestMethod]
    public void Leaving_ShowsWhatIsMissing()
    {
        var (form, name, _) = CreateForm();
        using var app = TestApplication.Show(form);
        app.Activate();
        name.Focus();
        Assert.IsNull(name.Error);
        app.PressKey(Key.Tab);
        app.ExpectTree("""
            Window "Test"
              TextBox "Name" = "" (Invalid, Required) error "This is required."
              TextBox "E-mail" = "" (Focused, Required)
              TextBox "Phone" = ""
            """);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        app.Type("A");
        Assert.IsNull(name.Error);
    }

    [TestMethod]
    public void AnotherWindowInFront_IsNoWayOut()
    {
        var (form, name, _) = CreateForm();
        using var app = TestApplication.Show(form);
        app.Activate();
        name.Focus();
        app.ChangeState(WindowState.None);
        Assert.IsNull(name.Error);
    }

    [TestMethod]
    public void Emptying_ShowsItAtOnce()
    {
        var (form, name, _) = CreateForm();
        using var app = TestApplication.Show(form);
        app.Activate();
        name.Focus();
        app.Type(" ");
        Assert.IsNull(name.Error, "A space is nothing, and there was nothing before.");
        app.Type("a");
        app.PressKey(Key.Backspace);
        Assert.AreEqual(Missing, name.Error);
    }

    [TestMethod]
    [DataRow("text", false)]
    [DataRow("text", true)]
    [DataRow("area", false)]
    [DataRow("area", true)]
    [DataRow("password", false)]
    public void EachField_KnowsWhoHasChangedIt(string kind, bool hasSource)
    {
        var text = new State<string>("");
        const string error = "Too short";
        Visual control = kind switch
        {
            "text" when hasSource => new TextBox().Text(text).Validate(Check),
            "text" => new TextBox().Validate(Check),
            "area" when hasSource => new TextArea().Text(text).Validate(Check),
            "area" => new TextArea().Validate(Check),
            _ => new PasswordBox().Validate(static password => Check(password.ToString())),
        };
        var field = new Field("Text", control) { IsRequired = true };
        using var app = TestApplication.Show(new Form(field, new Field("Next", new TextBox())));
        app.Activate();
        control.Focus();
        app.Type("a");
        Assert.IsNull(field.ShownError, "Somebody is writing.");
        app.PressKey(Key.Backspace);
        Assert.AreEqual(Missing, field.ShownError, "It was deleted.");
        app.Type("a");
        Assert.AreEqual(error, field.ShownError);

        // The app begins again while the keyboard is still there.
        app.Run(Clear);
        Assert.IsNull(field.ShownError);
        app.Type("b");
        Assert.IsNull(field.ShownError, "It is a new one.");
        app.PressKey(Key.Tab);
        Assert.AreEqual(error, field.ShownError);

        static string? Check(string text) => text.Length is 1 or 2 ? error : null;

        void Clear()
        {
            switch (control)
            {
                case PasswordBox password: password.Clear(); break;
                case TextBox when hasSource: case TextArea when hasSource: text.Value = ""; break;
                case TextBox box: box.Text = ""; break;
                default: ((TextArea)control).Text = ""; break;
            }
        }
    }

    [TestMethod]
    public void ACheck_WaitsWhileTheFieldIsNew()
    {
        var (form, _, mail) = CreateForm();
        using var app = TestApplication.Show(form);
        app.Activate();
        mail.Focus();
        app.Type("ada");
        Assert.AreEqual((null, false), (mail.Error, form.IsComplete));
        app.PressKey(Key.Tab);
        Assert.AreEqual(NoAddress, mail.Error);

        // Now it goes with each key.
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        app.PressKey(Key.End);
        app.Type("@");
        Assert.IsNull(mail.Error);
        app.PressKey(Key.Backspace);
        Assert.AreEqual(NoAddress, mail.Error);
    }

    [TestMethod]
    public void AWrongValueFromTheStart_IsAnErrorAtOnce()
    {
        var mail = new State<string>("nobody");
        var box = new TextBox().Text(mail).Validate(CheckAddress);
        using var app = TestApplication.Show(new Form(new Field("E-mail", box) { IsRequired = true }));
        Assert.AreEqual(NoAddress, box.Error);

        // The same for one that is loaded later.
        mail.Value = "";
        app.Turn();
        Assert.IsNull(box.Error);
        mail.Value = "somebody";
        app.Turn();
        Assert.AreEqual(NoAddress, box.Error);
    }

    [TestMethod]
    public void TheCheckOfTheApp_CanSayWhatIsMissing()
    {
        var box = new TextBox().Validate(static text => text.Length == 0 ? "Write your name." : null);
        var form = new Form(new Field("Name", box) { IsRequired = true });
        using var app = TestApplication.Show(form);
        Assert.IsNull(box.Error);
        Assert.IsFalse(Ask(app, form.Check));
        Assert.AreEqual("Write your name.", box.Error);
    }

    [TestMethod]
    public void WithoutIsRequired_NothingChanges()
    {
        var box = new TextBox().Validate(static text => text.Length == 0 ? "Write your name." : null);
        var form = new Form(new Field("Name", box), new Field("Phone", new TextBox()));
        using var app = TestApplication.Show(form);
        Assert.AreEqual(("Write your name.", false), (box.Error, form.IsComplete));
        box.Text = "Ada";
        Assert.AreEqual((null, true), (box.Error, form.IsComplete));
    }

    [TestMethod]
    public void Check_ShowsAll_AndGoesToTheFirst()
    {
        var (form, name, mail) = CreateForm();
        var saved = 0;
        var save = new Button("Save").Click(() => saved += form.Check() ? 1 : 0);
        using var app = TestApplication.Show(new VStack(form, save));
        app.Find(Role.Button, "Save").Click();
        Assert.AreEqual((0, Missing, NoAddress), (saved, name.Error, mail.Error));
        Assert.IsTrue(name.IsFocused);
        app.Type("Ada");
        Assert.IsNull(name.Error);
        app.Find(Role.Button, "Save").Click();
        Assert.IsTrue(mail.IsFocused);
        app.Type("ada@example.com");
        app.Find(Role.Button, "Save").Click();
        Assert.AreEqual((1, true), (saved, form.IsComplete));
    }

    /// <summary>A shortcut does not take the keyboard from the field in which somebody writes.</summary>
    [TestMethod]
    public void Check_EndsWhatSomebodyWrites()
    {
        var serial = new MaskedInput("0000") { Name = "Serial" };
        var form = new Form(new Field("Serial", serial));
        using var app = TestApplication.Show(form);
        app.Activate();
        serial.Focus();
        app.Type("12");
        Assert.AreEqual((null, false), (serial.Error, form.IsComplete));
        Assert.IsFalse(Ask(app, form.Check));
        Assert.AreEqual("Something is missing", serial.Error);
    }

    [TestMethod]
    public void IsComplete_TurnsAButtonOn()
    {
        var (form, name, mail) = CreateForm();
        using var app = TestApplication.Show(new VStack(form, new Button(new Command("Save", static () => { }) { CanExecute = () => form.IsComplete })));
        Assert.IsFalse(app.Find(Role.Button, "Save").IsEnabled);
        app.Run(() => (name.Text, mail.Text) = ("Ada", "ada@example.com"));
        Assert.IsTrue(app.Find(Role.Button, "Save").IsEnabled);
        app.Run(() => form.Add(new Field("City", new TextBox()) { IsRequired = true }));
        Assert.IsFalse(app.Find(Role.Button, "Save").IsEnabled);
    }

    [TestMethod]
    public void IsComplete_IsRightWithoutAWindow()
    {
        var (form, name, mail) = CreateForm();
        Assert.IsFalse(form.IsComplete);
        (name.Text, mail.Text) = ("Ada", "ada@example.com");
        Assert.IsTrue(form.IsComplete);
    }

    [TestMethod]
    public void WhatNobodyCanFill_DoesNotCount()
    {
        var (isHidden, isOff) = (new State<bool>(false), new State<bool>(false));
        var hidden = new Field("Hidden", new TextBox()) { IsRequired = true }.IsVisible(() => !isHidden.Value);
        var off = new Field("Off", new TextBox().IsEnabled(() => !isOff.Value)) { IsRequired = true };
        var form = new Form(new Group("Group", new VStack(hidden)), off, new Field("Read", new TextBox { IsReadOnly = true }) { IsRequired = true });
        using var app = TestApplication.Show(form);
        Assert.IsFalse(form.IsComplete);
        isHidden.Value = true;
        app.Turn();
        Assert.IsFalse(form.IsComplete);
        isOff.Value = true;
        app.Turn();
        Assert.IsTrue(form.IsComplete);
    }

    [TestMethod]
    public void AnErrorOfTheApp_Counts()
    {
        var error = new State<string?>("The name is taken.");
        var form = new Form(new Field("Name", new TextBox { Text = "Ada" }).Error(() => error.Value));
        using var app = TestApplication.Show(form);
        Assert.IsFalse(form.IsComplete);
        error.Value = null;
        app.Turn();
        Assert.IsTrue(form.IsComplete);
    }

    /// <summary>The app takes a finished text and clears the field, as after each entry of a list.</summary>
    [TestMethod]
    public void WhatTheAppEmpties_IsNew()
    {
        var name = new State<string>("");
        var box = new TextBox().Text(name).OnCommitted(_ => name.Value = "");
        using var app = TestApplication.Show(new Form(new Field("Name", box) { IsRequired = true }));
        app.Activate();
        box.Focus();
        for (var i = 0; i < 2; i++)
        {
            app.Type("Ada");
            app.PressKey(Key.Enter);
            app.Turn();
            Assert.AreEqual(("", null), (box.Text, box.Error));
        }
    }

    [TestMethod]
    public void BeginNew_IsQuietAgain()
    {
        var (form, name, mail) = CreateForm();
        using var app = TestApplication.Show(new VStack(form, new Button("Clear").Click(() =>
        {
            (name.Text, mail.Text) = ("", "");
            form.BeginNew();
        })));
        app.Run(() => _ = form.Check());
        Assert.AreEqual((Missing, NoAddress), (name.Error, mail.Error));

        // The press takes the keyboard from the first field.
        Assert.IsTrue(name.IsFocused);
        app.Find(Role.Button, "Clear").Click();
        Assert.AreEqual((null, null, false), (name.Error, mail.Error, form.IsComplete));
    }

    [TestMethod]
    public void BeginNew_KeepsTheErrorOfAWrongText()
    {
        var (form, _, mail) = CreateForm();
        mail.Text = "nobody";
        using var app = TestApplication.Show(form);
        app.Run(form.BeginNew);
        Assert.AreEqual(NoAddress, mail.Error);
    }

    /// <summary>An error is a line more. When it came with the press, what is pressed would go away below the pointer.</summary>
    [TestMethod]
    public void APress_ShowsTheErrorWhenItIsUp()
    {
        var (form, name, _) = CreateForm();
        var clicks = 0;
        var button = new Button("Cancel").Click(() => clicks++);
        using var app = TestApplication.Show(new VStack(form, button));
        app.Activate();
        name.Focus();
        var top = button.GetPositionInWindow().Y;
        app.Find(Role.Button, "Cancel").Hover();
        app.PointerDown();
        app.Turn();
        Assert.IsFalse(name.IsFocused);
        Assert.AreEqual((null, top), (name.Error, button.GetPositionInWindow().Y));
        app.PointerUp();
        app.Turn();
        Assert.AreEqual((1, Missing), (clicks, name.Error));
        Assert.IsGreaterThan(top, button.GetPositionInWindow().Y);
    }

    [TestMethod]
    public void APressThatEndsElsewhere_ShowsTheErrorToo()
    {
        var (form, name, _) = CreateForm();
        using var app = TestApplication.Show(new VStack(form, new Button("Cancel")));
        app.Activate();
        name.Focus();
        app.Find(Role.Button, "Cancel").Hover();
        app.PointerDown();
        app.ChangeState(WindowState.None);
        app.Turn();
        Assert.AreEqual(Missing, name.Error);
    }

    [TestMethod]
    public void ADialog_StaysUntilTheFormIsComplete_AndIsNewWhenItOpensAgain()
    {
        var (form, name, mail) = CreateForm();
        var add = new DialogButton("Add") { IsMain = true, Check = form.Check };
        var dialog = new Dialog("New person", form, add, DialogButton.Cancel);
        var owner = new Button("Open");
        using var app = TestApplication.Show(owner);
        app.Activate();
        app.Run(() => _ = dialog.ShowAsync(owner));
        Assert.AreEqual((true, null), (name.IsFocused, name.Error));

        // With the button and with Enter.
        app.Find(Role.Button, "Add").Click();
        Assert.AreEqual((true, Missing, true), (dialog.IsOpen, name.Error, name.IsFocused));
        app.Type("Ada");
        app.PressKey(Key.Enter);
        Assert.AreEqual((true, NoAddress, true), (dialog.IsOpen, mail.Error, mail.IsFocused));
        app.PressKey(Key.Escape);
        app.Turn();
        Assert.IsFalse(dialog.IsOpen);

        name.Text = "";
        app.Run(() => _ = dialog.ShowAsync(owner));
        Assert.AreEqual((null, null), (name.Error, mail.Error));
        app.Type("Ada");
        app.PressKey(Key.Tab);
        app.Type("ada@example.com");
        app.PressKey(Key.Enter);
        app.Turn();
        Assert.IsFalse(dialog.IsOpen);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ADialogThatIsLeft_ShowsNoErrorOnItsWayOut(bool isClick)
    {
        var (form, name, _) = CreateForm();
        var dialog = new Dialog("New person", form, new DialogButton("Add") { IsMain = true, Check = form.Check }, DialogButton.Cancel);
        var owner = new Button("Open");
        using var app = TestApplication.Show(owner, new TestOptions { HasMotion = true });
        app.Activate();
        app.Run(() => _ = dialog.ShowAsync(owner));
        app.FinishMotion();
        if (isClick)
        {
            app.Find(Role.Button, "Cancel").Hover();
            app.PointerDown();
            app.Turn();
            Assert.AreEqual((false, null), (name.IsFocused, name.Error));
            app.PointerUp();
        }
        else
        {
            app.PressKey(Key.Escape);
        }

        for (var i = 0; i < 10; i++)
        {
            Assert.IsNull(name.Error);
            app.Advance(TimeSpan.FromMilliseconds(20));
        }

        Assert.IsFalse(dialog.IsOpen);
    }

    /// <summary>One mechanism for all: what is empty differs, and nothing else.</summary>
    [TestMethod]
    public void EachControl_KnowsWhetherItIsEmpty()
    {
        var (day, time, country, kind, terms) = (new State<DateOnly?>(null), new State<TimeOnly?>(null), new State<string?>(null), new State<int>(-1), new State<bool>(false));
        var (city, area, password, combo) = (new State<string?>(null), new TextArea(), new PasswordBox(), new ComboBox("", "One", "Two"));
        var masked = new MaskedInput("00");
        Check(area, () => area.Text = "Words");
        Check(password, () => password.Set("secret"));
        Check(combo, () => combo.Text = "Two");
        Check(masked, () => masked.Text = "12");
        Check(new DatePicker(day), () => day.Value = new DateOnly(2027, 1, 7));
        Check(new TimePicker(time), () => time.Value = new TimeOnly(9, 0));
        Check(new Select<string?>(country, "Austria", "Brazil"), () => country.Value = "Brazil");
        Check(new ComboBox<string?>(city, "Vienna", "Recife"), () => city.Value = "Recife");
        Check(new SegmentedControl<int>(kind, 1, 2), () => kind.Value = 2);
        Check(new RadioGroup<int>(new RadioButton<int>(1, "One"), new RadioButton<int>(2, "Two")) { Value = -1 }, null);
        Check(new CheckBox("I accept the terms").IsOn(terms), () => terms.Value = true);

        static void Check(Visual control, Action? fill)
        {
            var field = new Field("Field", control) { IsRequired = true };
            var form = new Form(field);
            using var app = TestApplication.Show(form);
            Assert.AreEqual((null, false), (field.ShownError, form.IsComplete), control.ToString());
            Assert.IsFalse(Ask(app, form.Check));
            Assert.AreEqual(Missing, field.ShownError, control.ToString());
            Assert.Contains("error \"This is required.\"", app.GetTree());
            app.Run(fill ?? (() => ((RadioGroup<int>)control).Value = 2));
            Assert.AreEqual((null, true), (field.ShownError, form.IsComplete), control.ToString());
        }
    }

    [TestMethod]
    public void ANumber_IsNeverMissing_UntilSomebodyDeletesIt()
    {
        var box = new NumberBox<int>();
        var form = new Form(new Field("Count", box) { IsRequired = true });
        using var app = TestApplication.Show(form);
        Assert.AreEqual((null, true), (box.Error, form.IsComplete));
        app.Find(Role.NumberBox, "Count").Fill("");
        Assert.AreEqual((true, false), (box.Error is not null, form.IsComplete));
    }

    /// <summary>What opens from a field belongs to it.</summary>
    [TestMethod]
    public void AListThatOpens_IsNoWayOut()
    {
        var (date, choice) = (new DatePicker(), new Select<string?>((string?)null, "One", "Two"));
        var (first, second) = (new Field("Day", date) { IsRequired = true }, new Field("Choice", choice) { IsRequired = true });
        using var app = TestApplication.Show(new Form(first, second));
        app.Activate();
        date.Focus();
        app.PressKey(Key.Down, KeyModifiers.Alt);
        app.Turn();
        Assert.AreEqual((true, null), (date.IsOpen, first.ShownError));
        app.PressKey(Key.Escape);
        app.Turn();
        Assert.AreEqual((true, null), (date.IsFocused, first.ShownError));
        app.PressKey(Key.Tab);
        Assert.AreEqual(UIStringsError(date), first.ShownError);
        choice.Focus();
        app.Run(choice.Open);
        app.PressKey(Key.Escape);
        app.Turn();
        Assert.IsNull(second.ShownError);

        static string? UIStringsError(DatePicker date) => date.Error ?? "An error";
    }

    [TestMethod]
    public void HotReload_KeepsWhatIsShown()
    {
        TextBox? box = null;
        using var app = new TestApplication(() => new Window("Test") { Content = new Form(new Field("Name", box = new TextBox()) { IsRequired = true }) });
        app.Run(() => _ = app.Find<Form>().Visual.Check());
        Assert.AreEqual(Missing, box!.Error);
        app.Run(() => Assert.IsTrue(HotReload.Reload(app.Application)));
        app.Turn();
        Assert.AreEqual(Missing, box.Error);
    }

    [TestMethod]
    public void TheMark_IsForTheEye()
    {
        var field = new Field("Name", new TextBox()) { IsRequired = true };
        using var app = TestApplication.Show(new Form(field));
        Assert.AreEqual("Name\u00A0*", ((TextBlock)field.LabelPart).Text);
        app.Run(() => field.IsRequired = false);
        Assert.AreEqual("Name", ((TextBlock)field.LabelPart).Text);
        Assert.IsFalse(app.Find(Role.TextBox, "Name").States.HasFlag(SemanticStates.Required));
    }

    [TestMethod]
    [DoNotParallelize]
    public void Typing_AllocatesNoMoreThanWithoutIt()
    {
        var (with, without) = (Measure(isRequired: true), Measure(isRequired: false));
        Assert.AreEqual(without, with);

        static long Measure(bool isRequired)
        {
            var box = new TextBox { Text = "Ada" };
            using var app = TestApplication.Show(new Form(new Field("Name", box) { IsRequired = isRequired }));
            app.Activate();
            box.Focus();
            app.Type("abcabc");
            app.PressKey(Key.Left);
            app.PressKey(Key.Left);
            return app.Allocations(() => app.PressKey(Key.Left));
        }
    }

    private static bool Ask(TestApplication app, Func<bool> question)
    {
        var answer = false;
        app.Run(() => answer = question());
        return answer;
    }

    private static string? CheckAddress(string text) => text.Contains('@') ? null : NoAddress;

    private static (Form Form, TextBox Name, TextBox Mail) CreateForm()
    {
        var (name, mail) = (new TextBox(), new TextBox().Validate(CheckAddress));
        return (new Form(new Field("Name", name) { IsRequired = true }, new Field("E-mail", mail) { IsRequired = true }, new Field("Phone", new TextBox())), name, mail);
    }
}
