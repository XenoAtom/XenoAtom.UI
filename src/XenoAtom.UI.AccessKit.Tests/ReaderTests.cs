// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using static XenoAtom.Interop.accesskit;

namespace XenoAtom.UI.AccessKit.Tests;

[TestClass]
public class ReaderTests
{
    [TestMethod]
    public void Controls_SayWhatTheyAre()
    {
        var error = new State<string?>(null);
        var bridge = new ModelBridge();
        using var app = Create(bridge, () => new VStack(
            new Button("Go"),
            new TextBlock("A text"),
            new CheckBox("Check") { IsOn = true },
            new CheckBox("Part") { IsMixed = true },
            new Switch("Switch"),
            new ToggleButton("Toggle") { IsOn = true },
            new Slider { Name = "Level", Value = .5, Step = .1 },
            new Field("Host", new TextBox { Text = "one" }) { Help = "Where" }.Error(() => error.Value),
            new PasswordBox { Name = "Password" }));
        ((VStack)app.Application.Windows[0].Content!).Children[^1].Focus();
        app.Type("secret");
        app.Turn();
        var model = bridge.Window.Model;
        Assert.AreEqual(accesskit_role.ACCESSKIT_ROLE_WINDOW, model[model.Root].Role);
        Assert.AreEqual("Test", model[model.Root].Label);
        Assert.IsTrue(model.Find("Go").Has(accesskit_action.ACCESSKIT_ACTION_CLICK));
        Assert.AreEqual("A text", model.Find(accesskit_role.ACCESSKIT_ROLE_LABEL).Value);
        Assert.AreEqual(accesskit_toggled.ACCESSKIT_TOGGLED_TRUE, model.Find("Check").Toggled);
        Assert.AreEqual(accesskit_toggled.ACCESSKIT_TOGGLED_MIXED, model.Find("Part").Toggled);
        Assert.IsTrue(model.Find("Part").Has(accesskit_action.ACCESSKIT_ACTION_CLICK));
        Assert.AreEqual(accesskit_role.ACCESSKIT_ROLE_SWITCH, model.Find("Switch").Role);
        Assert.AreEqual((accesskit_role.ACCESSKIT_ROLE_BUTTON, accesskit_toggled.ACCESSKIT_TOGGLED_TRUE), (model.Find("Toggle").Role, model.Find("Toggle").Toggled!.Value));
        Assert.AreEqual(.5, model.Find("Level").Range!.Value.Value);
        Assert.IsTrue(model.Find("Level").Has(accesskit_action.ACCESSKIT_ACTION_INCREMENT));
        Assert.AreEqual(accesskit_orientation.ACCESSKIT_ORIENTATION_HORIZONTAL, model.Find("Level").Orientation);
        Assert.AreEqual("Where", model.Find("Host").Description);
        Assert.IsFalse(model.Find("Host").IsInvalid);
        Assert.IsNull(model.Find("Host").Value, "The text is in its parts.");
        Assert.AreEqual("one", model[model.Find("Host").Children[0]].Run!.Text);
        Assert.AreEqual("••••••", model[model.Find("Password").Children[0]].Run!.Text);
        Assert.IsFalse(model.Nodes.Any(static node => node.ToString().Contains("secret", StringComparison.Ordinal)));

        error.Value = "Nobody is there";
        app.Turn();
        Assert.IsTrue(model.Find("Host").IsInvalid);
        Assert.AreEqual("Nobody is there\nWhere", model.Find("Host").Description);
        CollectionAssert.AreEqual(new[] { "Host: Nobody is there" }, model.Said);
    }

    [TestMethod]
    public void AReader_FollowsWhoTypes()
    {
        var bridge = new ModelBridge();
        using var app = Create(bridge, static () => new VStack(new TextBox { Name = "Host", Text = "one two" }, new PasswordBox { Name = "Password" }));
        app.PressKey(Key.Tab);
        app.PressKey(Key.End);
        app.Turn();
        var model = bridge.Window.Model;
        Assert.AreEqual(model.Find("Host").Id, model.Focus);
        Assert.AreEqual((nuint)7, model.Find("Host").Selection!.Value.focus.character_index);
        app.Type("!");
        app.Turn();
        Assert.AreEqual((nuint)8, model.Find("Host").Selection!.Value.focus.character_index);
        app.PressKey(Key.Left, KeyModifiers.Shift);
        app.Turn();
        Assert.AreEqual((8u, 7u), ((uint)model.Find("Host").Selection!.Value.anchor.character_index, (uint)model.Find("Host").Selection!.Value.focus.character_index));

        app.PressKey(Key.Tab);
        app.Type("ab");
        app.Turn();
        Assert.IsNull(model.Find("Host").Selection);
        Assert.AreEqual((nuint)2, model.Find("Password").Selection!.Value.focus.character_index);
    }

    [TestMethod]
    [DataRow(1, 3, "axb")]
    [DataRow(3, 1, "axb")]
    [DataRow(0, 1, "x\U0001F600e\u0301b")]
    [DataRow(4, 4, "a\U0001F600e\u0301bx")]
    public void InAPassword_AReaderSelectsTheDots(int anchor, int focus, string expected)
    {
        // Two of the four dots stand for two UTF-16 units each.
        var bridge = new ModelBridge();
        var box = new PasswordBox { Name = "Password" };
        box.Set("a\U0001F600e\u0301b");
        using var app = Create(bridge, () => box);
        app.PressKey(Key.Tab);
        app.Turn();
        var field = bridge.Window.Model.Find("Password");
        Assert.AreEqual("••••", bridge.Window.Model[field.Children[0]].Run!.Text);
        bridge.Window.Reader!.Act(new ReaderAction(field.Id, SemanticActions.None, Selection: new accesskit_text_selection
        {
            anchor = new accesskit_text_position { node = field.Children[0], character_index = (nuint)anchor },
            focus = new accesskit_text_position { node = field.Children[0], character_index = (nuint)focus },
        }));
        app.Turn();

        // Nobody hears where the caret is. It would say something about the password.
        Assert.AreEqual((nuint)4, bridge.Window.Model.Find("Password").Selection!.Value.focus.character_index);
        app.Type("x");
        app.Turn();
        Assert.IsTrue(box.Use(characters => characters.SequenceEqual(expected)));
    }

    [TestMethod]
    [DataRow(0.4956140350877193, 0, 1, 0, 0.496)]
    [DataRow(0.00012345, 0, 1, 0.00005, 0.00012)]
    [DataRow(1234.5678, 0, 20000, 0, 1235)]
    [DataRow(-6.04999, -60, 6, 0.1, -6.05)]
    [DataRow(1.0 / 3, 1.0 / 3, 1, 0, 1.0 / 3)]
    [DataRow(0.777777777777, 1.0 / 3, 1, 0, 0.7777778)]
    public void ANumber_HasOnlyTheDigitsThatAPersonNeeds(double value, double minimum, double maximum, double step, double expected)
    {
        var bridge = new ModelBridge();
        using var app = Create(bridge, () => new Slider { Name = "Mix", Minimum = minimum, Maximum = maximum, Step = step, Value = value });
        app.Turn();
        Assert.AreEqual(expected, bridge.Window.Model.Find("Mix").Range!.Value.Value);
    }

    [TestMethod]
    public void AHintThatContainsThePassword_StaysAsItWas()
    {
        // The framework hides a text that quotes the password. A reader that says the change would tell that the password is a part of the hint.
        var bridge = new ModelBridge();
        var box = new PasswordBox { Name = "Secret", Placeholder = "Password" };
        using var app = Create(bridge, () => box);
        app.PressKey(Key.Tab);
        app.Turn();
        foreach (var letter in "abc")
        {
            Assert.AreEqual("Password", bridge.Window.Model.Find("Secret").Description);
            app.Type(letter.ToString());
            app.Turn();
        }

        Assert.AreEqual("Password", bridge.Window.Model.Find("Secret").Description);
        app.Run(() => box.Set("a"));
        app.Turn();
        bridge.Window.Restart();
        app.Turn();

        // Somebody who comes now has never heard it.
        Assert.IsNull(bridge.Window.Model.Find("Secret").Description);
    }

    [TestMethod]
    public void AnErrorThatQuotesThePassword_IsNotSaid()
    {
        var bridge = new ModelBridge();
        var box = new PasswordBox { Name = "Secret" }.Validate(static password => password.IsEmpty ? null : $"{password} is too short");
        using var app = Create(bridge, () => new VStack(box, new Button("Go")));
        app.PressKey(Key.Tab);
        app.Type("ab");
        app.PressKey(Key.Tab);
        app.Turn();
        var field = bridge.Window.Model.Find("Secret");
        Assert.IsTrue(field.IsInvalid);
        Assert.IsNull(field.Description);
        Assert.IsEmpty(bridge.Window.Model.Said);
    }

    [TestMethod]
    public void ARequiredField_IsSaid_AndIsNoErrorWhileItIsNew()
    {
        var bridge = new ModelBridge();
        using var app = Create(bridge, () => new VStack(new Field("Name", new TextBox()) { IsRequired = true }, new Button("Go")));
        var field = bridge.Window.Model.Find("Name");
        Assert.IsTrue(field.IsRequired && !field.IsInvalid);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Tab);
        app.Turn();
        field = bridge.Window.Model.Find("Name");
        Assert.IsTrue(field.IsRequired && field.IsInvalid);
        Assert.AreEqual("This is required.", field.Description);
    }

    [TestMethod]
    public void AText_IsSentOnlyWhereItChanges()
    {
        var bridge = new ModelBridge();
        var text = new string('a', 600);
        var name = new State<string>("Host");
        using var app = Create(bridge, () => new TextBox { Text = text }.Name(() => name.Value));
        app.Turn();
        name.Value = "Other";
        app.Turn();
        Assert.HasCount(1, bridge.Window.Updates[^1].Nodes);
        app.PressKey(Key.Tab);
        app.PressKey(Key.End);
        app.Type("b");
        app.Turn();
        Assert.HasCount(2, bridge.Window.Updates[^1].Nodes);
    }

    [TestMethod]
    public void AText_CanGrowAndComeBack()
    {
        var bridge = new ModelBridge();
        var isShown = new State<bool>(true);
        var field = new TextBox { Name = "Host", Text = new string('a', 255) };
        using var app = Create(bridge, () => new VStack(new Button("Go"), new Plate(field).IsVisible(() => isShown.Value)));
        app.Turn();

        // The first part is the same, but there is one after it now.
        field.Text += "b";
        app.Turn();
        var first = bridge.Window.Model.Find("Host").Children[0];
        Assert.AreEqual(bridge.Window.Model.Find("Host").Children[1], bridge.Window.Model[first].NextOnLine);

        // AccessKit forgets the text of a field that is not there.
        isShown.Value = false;
        app.FinishMotion();
        Assert.IsFalse(bridge.Window.Model.Nodes.Any(static node => node.Label == "Host"));
        isShown.Value = true;
        app.FinishMotion();
        Assert.AreEqual(first, bridge.Window.Model.Find("Host").Children[0]);
        Assert.IsNull(bridge.Failure, $"{bridge.Failure}");
    }

    [TestMethod]
    public void AVisualThatComesBack_IsAnotherOne()
    {
        var bridge = new ModelBridge();
        var button = new Button("Go");
        var panel = new VStack(button);
        using var app = Create(bridge, () => panel);
        app.Turn();
        var before = bridge.Window.Model.Find("Go").Id;
        panel.Remove(button);
        panel.Add(button);
        app.Turn();
        Assert.AreNotEqual(before, bridge.Window.Model.Find("Go").Id);
        Assert.IsNull(bridge.Failure, $"{bridge.Failure}");
    }

    [TestMethod]
    public void AnotherDisplay_HasAnotherScale()
    {
        var bridge = new ModelBridge();
        using var app = Create(bridge, static () => new Button("Go"));
        app.Turn();
        app.SetScale(1.5);
        app.Turn();
        Assert.AreEqual(1.5, bridge.Window.Model[bridge.Window.Model.Root].Scale);
    }

    [TestMethod]
    public void Choices_KnowTheirPlace()
    {
        var bridge = new ModelBridge();
        var value = new State<int>(2);
        var hasThird = new State<bool>(false);
        using var app = Create(bridge, () => new RadioGroup<int>(value, new RadioButton<int>(1, "One"), new RadioButton<int>(2, "Two"), new If(() => hasThird.Value, static () => new RadioButton<int>(3, "Three"))));
        app.Turn();
        var model = bridge.Window.Model;
        Assert.AreEqual((1, accesskit_toggled.ACCESSKIT_TOGGLED_TRUE), (model.Find("Two").PositionInSet!.Value, model.Find("Two").Toggled!.Value));
        Assert.AreEqual(accesskit_toggled.ACCESSKIT_TOGGLED_FALSE, model.Find("One").Toggled);
        Assert.AreEqual(2, model.Find(accesskit_role.ACCESSKIT_ROLE_RADIO_GROUP).SizeOfSet);
        hasThird.Value = true;
        app.Turn();
        Assert.AreEqual(3, model.Find(accesskit_role.ACCESSKIT_ROLE_RADIO_GROUP).SizeOfSet);
        Click(bridge, "Three");
        app.Turn();
        Assert.AreEqual(3, value.Value);
    }

    /// <summary>What a list, a tree and a table with rows that are not there will say. The controls come with plan 13.</summary>
    [TestMethod]
    public void AVirtualList_SaysHowManyThereAre()
    {
        var bridge = new ModelBridge();
        var scrolled = new List<string>();
        using var app = Create(bridge, () => new VStack(
            new Described(
                static (ref semantics) => (semantics.Role, semantics.Name, semantics.ItemCount) = (Role.List, "Log", 100_000),
                new Described(static (ref semantics) => (semantics.Role, semantics.Name, semantics.Position, semantics.States) = (Role.ListItem, "Third", new SemanticPosition(2, 100_000), SemanticStates.Selected)),
                new Described(static (ref semantics) => (semantics.Role, semantics.Name, semantics.Position, semantics.Actions) = (Role.ListItem, "Fourth", new SemanticPosition(3, 100_000), SemanticActions.ScrollIntoView)) { Acted = request => scrolled.Add($"{request.Action}") }),
            new Described(
                static (ref semantics) => (semantics.Role, semantics.Name, semantics.ItemCount) = (Role.Grid, "Hosts", 5000),
                new Described(static (ref semantics) => semantics.Role = Role.Row, new Described(static (ref semantics) => (semantics.Role, semantics.Name, semantics.Position) = (Role.ColumnHeader, "Address", new SemanticPosition(1, 4)))),
                new Described(
                    static (ref semantics) => (semantics.Role, semantics.Position) = (Role.Row, new SemanticPosition(4000, 5000)),
                    new Described(static (ref semantics) => (semantics.Role, semantics.Name, semantics.Position) = (Role.Cell, "10.0.0.1", new SemanticPosition(1, 4))))),
            new Described(
                static (ref semantics) => (semantics.Role, semantics.Name) = (Role.Tree, "Files"),
                new Described(
                    static (ref semantics) => (semantics.Role, semantics.Name, semantics.Actions, semantics.States) = (Role.TreeItem, "src", SemanticActions.Collapse, SemanticStates.Expanded),
                    new Described(static (ref semantics) => (semantics.Role, semantics.Name) = (Role.TreeItem, "main"))))));
        app.Turn();
        var model = bridge.Window.Model;
        Assert.AreEqual(100_000, model.Find("Log").SizeOfSet);
        Assert.AreEqual((2, true), (model.Find("Third").PositionInSet!.Value, model.Find("Third").IsSelected!.Value));
        Assert.IsFalse(model.Find("Fourth").IsSelected);
        bridge.Window.Reader!.Act(new ReaderAction(model.Find("Fourth").Id, SemanticActions.ScrollIntoView));
        app.Turn();
        CollectionAssert.AreEqual(new[] { "ScrollIntoView" }, scrolled);

        var grid = model.Find("Hosts");
        Assert.AreEqual((5000, 4), (grid.RowCount!.Value, grid.ColumnCount!.Value));
        Assert.IsNull(grid.SizeOfSet);
        Assert.AreEqual(1, model.Find("Address").ColumnIndex);
        Assert.AreEqual(1, model.Find("10.0.0.1").ColumnIndex);
        Assert.AreEqual(4000, model.Nodes.Single(static node => node.RowIndex is not null).RowIndex);
        Assert.AreEqual((0, true), (model.Find("src").Level!.Value, model.Find("src").IsExpanded!.Value));
        Assert.IsTrue(model.Find("src").Has(accesskit_action.ACCESSKIT_ACTION_CLICK) && model.Find("src").Has(accesskit_action.ACCESSKIT_ACTION_COLLAPSE));
        Assert.AreEqual(1, model.Find("main").Level);
    }

    [TestMethod]
    public void AnAction_ComesFromTheReader()
    {
        var bridge = new ModelBridge();
        var origins = new List<ActionOrigin>();
        using var app = Create(bridge, () => new Described(static (ref semantics) => (semantics.Role, semantics.Name, semantics.Actions) = (Role.CheckBox, "Own", SemanticActions.Toggle | SemanticActions.SetValue))
        {
            Acted = request => origins.Add(request.Origin),
        });
        app.Turn();
        Click(bridge, "Own");
        app.Turn();
        Assert.AreEqual(ActionOrigin.ScreenReader, origins.Single());
        Assert.IsTrue(origins[0].IsFromProgram);

        // Neither a number that nobody has, nor an action that nobody knows, does something.
        bridge.Window.Reader!.Act(new ReaderAction(12345, SemanticActions.Press));
        bridge.Window.Reader.Act(new ReaderAction(ulong.MaxValue, SemanticActions.Press));
        bridge.Window.Reader.Act(new ReaderAction(bridge.Window.Model.Find("Own").Id, SemanticActions.None));
        app.Turn();
        Assert.HasCount(1, origins);
    }

    [TestMethod]
    public unsafe void ARequest_IsRead()
    {
        var request = new accesskit_action_request { action = accesskit_action.ACCESSKIT_ACTION_CLICK, target_node = 7 };
        Assert.AreEqual((7ul, true), (ReaderAction.Create(request).Target, (ReaderAction.Create(request).Actions & SemanticActions.Toggle) != 0));
        request.action = accesskit_action.ACCESSKIT_ACTION_SET_VALUE;
        Assert.AreEqual(SemanticActions.None, ReaderAction.Create(request).Actions, "It has no value.");
        request.data.has_value = true;
        request.data.value.tag = accesskit_action_data_Tag.ACCESSKIT_ACTION_DATA_NUMERIC_VALUE;
        request.data.value.accesskit_action_data__field_1.accesskit_action_data__union_0__field_2.numeric_value = 1.5;
        Assert.AreEqual(1.5, ReaderAction.Create(request).Number);
        var text = Marshal.StringToCoTaskMemUTF8("Zoë");
        request.data.value.tag = accesskit_action_data_Tag.ACCESSKIT_ACTION_DATA_VALUE;
        request.data.value.accesskit_action_data__field_1.accesskit_action_data__union_0__field_1.value = (byte*)text;
        Assert.AreEqual("Zoë", ReaderAction.Create(request).Value);
        Marshal.FreeCoTaskMem(text);
        request.action = accesskit_action.ACCESSKIT_ACTION_SCROLL_DOWN;
        Assert.AreEqual(SemanticActions.None, ReaderAction.Create(request).Actions);
    }

    [TestMethod]
    public void AReader_SelectsAPartOfAText()
    {
        var bridge = new ModelBridge();
        using var app = Create(bridge, static () => new TextBox { Name = "Host", Text = "one two" });
        app.PressKey(Key.Tab);
        app.Turn();
        var field = bridge.Window.Model.Find("Host");
        var run = field.Children[0];
        var wanted = new accesskit_text_selection { anchor = new accesskit_text_position { node = run, character_index = 7 }, focus = new accesskit_text_position { node = run, character_index = 4 } };
        bridge.Window.Reader!.Act(new ReaderAction(field.Id, SemanticActions.None, Selection: wanted));
        app.Turn();
        Assert.AreEqual(wanted, bridge.Window.Model.Find("Host").Selection);
    }

    [TestMethod]
    public void AnAnnouncement_IsSaidEachTime()
    {
        var bridge = new ModelBridge();
        using var app = Create(bridge, static () => new Button("Go"));
        app.Turn();
        var window = app.Application.Windows[0];
        window.Announce("Saved");
        app.Turn();
        window.Announce("Saved");
        window.Announce("Lost", isUrgent: true);
        app.Turn();
        var model = bridge.Window.Model;
        CollectionAssert.AreEqual(new[] { "Saved", "Saved", "Lost" }, model.Said);
        Assert.AreEqual(accesskit_live.ACCESSKIT_LIVE_ASSERTIVE, model.Nodes.Single(static node => node.Value == "Lost").Live);
    }

    [TestMethod]
    public void AnAnnouncement_GoesAfterAWhile()
    {
        var bridge = new ModelBridge();
        var name = new State<string>("a");
        using var app = Create(bridge, () => new Button("Go").Name(() => name.Value));
        app.Turn();
        var tree = new AccessTree(isForLinux: false);
        var updates = new List<Inspection.SemanticUpdate>();
        using var listening = app.Inspector.Semantics.Listen(updates.Add);
        app.Application.Windows[0].Announce("Saved");
        app.Turn();
        name.Value = "b";
        app.Turn();
        tree.Apply(updates[0], 0);
        var model = new AccessModel();
        model.Apply(tree.Take(isWhole: true));
        tree.Apply(updates[1], 0);
        model.Apply(tree.Take(isWhole: false));
        Assert.AreEqual("Saved", model.Nodes.Single(static node => node.Live is not null).Value);
        tree.Apply(updates[2], AccessTree.AnnouncementTime + 1);
        model.Apply(tree.Take(isWhole: false));
        Assert.IsFalse(model.Nodes.Any(static node => node.Live is not null));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnError_IsSaidOnce(bool isForLinux)
    {
        // Orca says the new description of what has the keyboard by itself.
        var bridge = new ModelBridge { IsForLinux = isForLinux };
        var (first, second) = (new State<string?>(null), new State<string?>(null));
        var box = new TextBox();
        using var app = Create(bridge, () => new VStack(new Field("Host", box).Error(() => first.Value), new Field("Port", new TextBox()).Error(() => second.Value)));
        app.Run(() => box.Focus());
        app.Turn();
        first.Value = "Nobody is there";
        app.Turn();
        CollectionAssert.AreEqual(isForLinux ? [] : new[] { "Host: Nobody is there" }, bridge.Window.Model.Said);
        bridge.Window.Model.Said.Clear();
        second.Value = "Use a number";
        app.Turn();
        CollectionAssert.AreEqual(new[] { "Port: Use a number" }, bridge.Window.Model.Said);
    }

    [TestMethod]
    public void OnLinux_AComboBoxHasItsChoiceInAField()
    {
        var bridge = new ModelBridge { IsForLinux = true };
        var select = new Select<string>("48 kHz", "44.1 kHz", "48 kHz") { Name = "Sample rate", Placeholder = "No choice" };
        using var app = Create(bridge, () => select);
        app.Turn();
        Assert.AreEqual("48 kHz", GetChoice());
        Assert.IsNull(Find().Description);
        app.Run(() => select.Value = "44.1 kHz");
        app.Turn();
        Assert.AreEqual("44.1 kHz", GetChoice());
        app.Run(() => select.Value = "8 kHz");
        app.Turn();
        Assert.IsEmpty(Find().Children);
        Assert.AreEqual("No choice", Find().Description);
        app.Run(() => select.Open());
        app.Turn();

        AccessNode Find() => bridge.Window.Model.Nodes.Single(static node => node.Label == "Sample rate");

        string? GetChoice()
        {
            var field = bridge.Window.Model[Find().Children.Single()];
            Assert.AreEqual((accesskit_role.ACCESSKIT_ROLE_TEXT_INPUT, true), (field.Role, field.IsReadOnly));
            return bridge.Window.Model[field.Children.Single()].Run!.Text;
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFieldWithAList_IsAnEditableChoice(bool isForLinux)
    {
        var bridge = new ModelBridge { IsForLinux = isForLinux };
        var combo = new ComboBox<string>("York", "Aachen", "New York", "York") { Name = "City" };
        using var app = Create(bridge, () => new VStack(combo, new Select<string>("48 kHz", "48 kHz") { Name = "Sample rate" }));
        app.Turn();
        Assert.AreEqual(accesskit_role.ACCESSKIT_ROLE_COMBO_BOX, Find("Sample rate").Role);
        Assert.AreEqual(accesskit_role.ACCESSKIT_ROLE_EDITABLE_COMBO_BOX, Find("City").Role);
        Assert.AreEqual("York", GetText(), "Its text is in it, and not in a field of its own.");
        combo.Focus();
        combo.SelectAll();
        app.Turn();
        app.Type("ne");
        Assert.AreEqual("ne", GetText());
        combo.IsReadOnly = true;
        app.Turn();
        Assert.AreEqual(accesskit_role.ACCESSKIT_ROLE_EDITABLE_COMBO_BOX, Find("City").Role);

        AccessNode Find(string name) => bridge.Window.Model.Nodes.Single(node => node.Label == name);

        string GetText() => string.Concat(Find("City").Children.Select(child => bridge.Window.Model[child].Run?.Text));
    }

    [TestMethod]
    public void AToast_IsSaidAndALampIsNot()
    {
        var bridge = new ModelBridge();
        var hasLamps = new State<bool>(false);
        var owner = new Button("Go");
        using var app = Create(bridge, () => new VStack(owner, new If(() => hasLamps.Value, static () => new VStack(new Lamp("Database", LampState.Ok), new Lamp("Cache", LampState.Ok)))));
        app.Turn();
        hasLamps.Value = true;
        app.Turn();
        Assert.IsEmpty(bridge.Window.Model.Said);
        Toast.Show(owner, "3 files are in the trash");
        app.Turn();
        CollectionAssert.AreEqual(new[] { "3 files are in the trash" }, bridge.Window.Model.Said);
    }

    [TestMethod]
    public void AToast_SaysWhatChangesInIt()
    {
        var bridge = new ModelBridge();
        var isCopying = new State<bool>(true);
        var owner = new Button("Go");
        using var app = Create(bridge, () => owner);
        app.Turn();
        var lamp = new Lamp().Text(() => isCopying.Value ? "Copying 12 takes" : "12 takes are copied").State(() => isCopying.Value ? LampState.Busy : LampState.Ok);
        Toast.Show(owner, lamp, new Command("Show", static () => { })).StaysOpen = true;
        app.Turn();
        CollectionAssert.AreEqual(new[] { "Copying 12 takes" }, bridge.Window.Model.Said);
        isCopying.Value = false;
        app.Turn();
        CollectionAssert.AreEqual(new[] { "Copying 12 takes", "12 takes are copied" }, bridge.Window.Model.Said);
    }

    [TestMethod]
    public void AToastWithAButton_SaysOnlyItsText()
    {
        var bridge = new ModelBridge();
        var owner = new Button("Go");
        using var app = Create(bridge, () => owner);
        app.Turn();
        Toast.Show(owner, "3 files are in the trash", new Command("Undo", static () => { }));
        app.Turn();
        CollectionAssert.AreEqual(new[] { "3 files are in the trash" }, bridge.Window.Model.Said);
    }

    [TestMethod]
    public void AToastOfASecret_IsNotSaid()
    {
        var bridge = new ModelBridge();
        var owner = new PasswordBox { Name = "Password" };
        using var app = Create(bridge, () => owner);
        app.Turn();
        Toast.Show(owner, "hunter2 is too short");
        app.Turn();
        Assert.IsEmpty(bridge.Window.Model.Said);
        Assert.IsFalse(bridge.Window.Model.Nodes.Any(static node => (node.Label ?? node.Value)?.Contains("hunter2", StringComparison.Ordinal) == true));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void APopup_IsInItsWindow(bool hasWindow)
    {
        var bridge = new ModelBridge();
        var owner = new Button("Open");
        var popup = new Popup(new Button("Inside"));
        owner.Click(() => popup.Open(owner));
        var options = new TestOptions { ScreenReaders = bridge };
        using var app = new TestApplication(() => new Window("Test") { Content = owner }, hasWindow ? options : options with { Features = options.Features & ~PlatformFeatures.Popups });
        app.Turn();
        Click(bridge, "Open");
        app.Turn();
        app.FinishMotion();
        Assert.HasCount(1, bridge.Windows);
        Click(bridge, "Inside");
        app.Turn();
        popup.Close();
        app.FinishMotion();
        Assert.IsFalse(bridge.Window.Model.Nodes.Any(static node => node.Label == "Inside"));
    }

    [TestMethod]
    public void AReader_CanComeAndGo()
    {
        var bridge = new ModelBridge();
        var name = new State<string>("a");
        ModelAdapter adapter;
        using (var app = Create(bridge, () => new VStack(new Button("Go").Name(() => name.Value), new TextBox { Name = "Host", Text = "one" })))
        {
            app.Turn();
            adapter = bridge.Window;
            var runs = app.Inspector.Semantics.RunCount;
            Assert.IsGreaterThan(0, runs);
            for (var i = 0; i < 100; i++)
            {
                adapter.Reader!.Deactivate();
                app.Turn();
                Assert.AreEqual(0, app.Inspector.Semantics.RunCount);
                name.Value = $"{i}";
                app.Turn();
                adapter.Restart();
                app.Turn();
                Assert.AreEqual(runs, app.Inspector.Semantics.RunCount);
                Assert.AreEqual($"{i}", adapter.Model.Find(accesskit_role.ACCESSKIT_ROLE_BUTTON).Label);
            }
        }

        // A message of the system can come late.
        Assert.IsTrue(adapter.HasEnded);
        Assert.IsNull(adapter.Reader);
    }

    [TestMethod]
    public void ACallAfterTheEnd_DoesNothing()
    {
        var bridge = new ModelBridge();
        ReaderWindow reader;
        using (var app = Create(bridge, static () => new Button("Go")))
        {
            app.Turn();
            reader = bridge.Window.Reader!;
        }

        var count = bridge.Window.Updates.Count;
        reader.Activate();
        reader.Act(new ReaderAction(bridge.Window.Model.Find("Go").Id, SemanticActions.Press));
        reader.Deactivate();
        Assert.HasCount(count, bridge.Window.Updates);
    }

    [TestMethod]
    public void AnErrorOfTheBridge_ReachesTheApp()
    {
        var bridge = new ModelBridge();
        var name = new State<string>("a");
        using var app = Create(bridge, () => new Button("Go").Name(() => name.Value));
        app.Turn();
        var failures = new List<Exception>();
        app.Application.Failed += failures.Add;
        bridge.Window.Failure = new InvalidOperationException("Wrong");
        name.Value = "b";
        app.Turn();
        app.Turn();
        Assert.AreSame(bridge.Window.Failure, failures.Single().InnerException ?? failures.Single());
        Assert.AreEqual(0, app.Inspector.Semantics.RunCount);
    }

    private static void Click(ModelBridge bridge, string label)
    {
        var node = bridge.Window.Model.Find(label);
        Assert.IsTrue(node.Has(accesskit_action.ACCESSKIT_ACTION_CLICK));
        bridge.Window.Reader!.Act(ReaderAction.Create(new accesskit_action_request { action = accesskit_action.ACCESSKIT_ACTION_CLICK, target_node = node.Id }));
    }

    private static TestApplication Create(ModelBridge bridge, Func<Visual> content) => new(() => new Window("Test") { Content = content() }, new TestOptions { ScreenReaders = bridge });
}
