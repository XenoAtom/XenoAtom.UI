// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Names and values, each with an editor.</summary>
[TestClass]
public sealed class PropertyGridTests
{
    private readonly State<int> _memory = new(80);
    private readonly State<int> _processor = new(62);
    private readonly State<bool> _restarts = new(true);
    private readonly State<string> _title = new("Mixer");
    private readonly State<Density> _density = new(Density.Regular);

    [TestMethod]
    public void PropertyGrid_KeepsTheContract() => ControlContract.Verify(static () => new PropertyGrid(new TextProperty("Name", new State<string>("Mixer")), new NumberProperty<int>("Memory", new State<int>(80)) { Default = 64 }, new TextProperty("Note", new State<string>(""))), new ContractOptions
    {
        Change = static control => ((PropertyGrid)control).NameShare = ((PropertyGrid)control).NameShare == .4 ? .6 : .4,
    });

    [TestMethod]
    public void PropertyGrid_LooksLikeTimbre() => StateSheet.Capture(static () => new Plate(new PropertyGridTests().Create()) { Width = 300, Height = 330 }, new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("The dot", static (app, _) => app.Find(Role.Button, "Reset Memory").Hover()),
            new("With the keyboard", static (app, _) =>
            {
                app.PressKey(Key.Tab);
                app.PressKey(Key.Tab);
            }),
            new("Search", static (app, _) =>
            {
                Grid(app).ShowsSearch = true;
                app.Turn();
                app.Find(Role.SearchBox).Focus();
                app.Type("e");
            }),
            new("An error", static (app, _) =>
            {
                app.Find(Role.TextBox, "Port").Focus();
                app.PressKey(Key.A, KeyModifiers.Control);
                app.Type("x");
                app.PressKey(Key.Enter);
            }),
            ControlState.Disabled,
            new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
        ],
    }).Verify();

    [TestMethod]
    public void EachValue_HasItsEditor()
    {
        using var app = Show(Create());
        app.Find(Role.Switch, "Restart").Click();
        Assert.IsFalse(_restarts.Value);
        app.Find(Role.TextBox, "Title").Focus();
        app.PressKey(Key.End);
        app.Type("!");
        Assert.AreEqual("Mixer!", _title.Value);
        app.Find(Role.ComboBox, "Density").Click();
        app.Find(Role.ListItem, "Compact").Click();
        Assert.AreEqual(Density.Compact, _density.Value);

        // The app changes it itself.
        app.Run(() => _memory.Value = 12);
        StringAssert.StartsWith(app.Find(Role.NumberBox, "Memory").Node.Value, "12");
    }

    [TestMethod]
    public void ADot_BringsTheDefaultBack()
    {
        using var app = Show(Create());
        Assert.IsFalse(app.Exists(Role.Button, "Reset Processor"), "No default is known.");
        Assert.IsFalse(app.Exists(Role.Button, "Reset Title"), "It is the default.");
        var place = app.Find(Role.NumberBox, "Memory").Bounds;
        app.Find(Role.Button, "Reset Memory").Click();
        Assert.AreEqual(64, _memory.Value);
        Assert.IsFalse(app.Exists(Role.Button, "Reset Memory"));
        Assert.AreEqual(place, app.Find(Role.NumberBox, "Memory").Bounds, "Nothing moves.");

        // With the keys. The dot goes, and the editor gets the keyboard.
        app.Run(() => _memory.Value = 65);
        app.Find(Role.Button, "Reset Memory").Focus();
        app.PressKey(Key.Space);
        Assert.AreEqual(64, _memory.Value);
        Assert.IsTrue(app.Find(Role.NumberBox, "Memory").IsFocused);
    }

    [TestMethod]
    public void Groups_OpenAndClose()
    {
        var grid = Create();
        using var app = Show(grid);
        Assert.IsTrue(app.Find(Role.TextBox, "Title").Bounds.Top < app.Find(Role.Button, "Limits").Bounds.Top, "What has no group is the first.");
        app.Find(Role.Button, "Limits").Click();
        Assert.IsTrue(grid.ClosedGroups.Contains("Limits"));
        Assert.IsFalse(app.Exists(Role.NumberBox, "Memory"));
        Assert.IsTrue(app.Exists(Role.Switch, "Restart"));

        // The app can do it, too.
        app.Run(() => grid.ClosedGroups.Clear());
        Assert.IsTrue(app.Exists(Role.NumberBox, "Memory"));
    }

    [TestMethod]
    public void Search_LeavesWhatFits_AndOpensItsGroup()
    {
        var grid = Create();
        grid.ShowsSearch = true;
        grid.ClosedGroups.Add("Limits");
        using var app = Show(grid);
        app.Find(Role.SearchBox).Focus();
        app.Type("mem");
        Assert.IsTrue(app.Exists(Role.NumberBox, "Memory"));
        Assert.IsFalse(app.Exists(Role.NumberBox, "Processor"));
        Assert.IsFalse(app.Exists(Role.Button, "Start"), "A group without a property that fits is not there.");

        // A press on the title does nothing now, and is not remembered.
        app.Find(Role.Button, "Limits").Click();
        Assert.IsTrue(app.Exists(Role.NumberBox, "Memory"));
        app.Find(Role.SearchBox).Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("nothing like this");
        Assert.IsTrue(app.Exists(Role.Text, "No property has this name."));
        app.PressKey(Key.Escape);
        Assert.IsTrue(app.Exists(Role.Switch, "Restart"));
        Assert.IsFalse(app.Exists(Role.NumberBox, "Memory"), "It is closed as before.");
    }

    [TestMethod]
    public void AValueThatNobodyCanChange_IsAText()
    {
        var count = new State<int>(3);
        var date = new State<string?>(null);
        using var app = Show(new PropertyGrid(
            new NumberProperty<int>("Twice", new Computed<int>(() => count.Value * 2)) { Unit = "KiB", Default = 1 },
            new Property<string?>("Date", new Computed<string?>(() => date.Value), static _ => throw new InvalidOperationException("It is never asked."))));
        Assert.IsTrue(app.Exists(Role.Text, "6 KiB"));
        Assert.IsTrue(app.Exists(Role.Text, "Not set"));
        Assert.IsFalse(app.Exists(Role.NumberBox) || app.Exists(Role.Button), "It cannot go back to its default either.");
        app.Run(() => (count.Value, date.Value) = (4, "Today"));
        Assert.IsTrue(app.Exists(Role.Text, "8 KiB") && app.Exists(Role.Text, "Today"));
    }

    [TestMethod]
    public void ThePropertiesOfAControl_AreThere()
    {
        var button = new Button("Save") { MinWidth = 50 };
        var properties = PropertyList.Of(button);
        Assert.AreEqual("Button", properties[0].Group, "What is special for it comes first.");
        Assert.AreEqual("Visual", properties[^1].Group);
        Assert.AreEqual(properties.Count, properties.DistinctBy(static property => property.Name).Count());
        var width = properties.Single(static property => property.Name == "MinWidth");
        Assert.IsTrue(width.IsChanged && !width.IsReadOnly);

        using var app = Show(new VStack(button, new PropertyGrid(properties).Grow(1)) { VerticalAlignment = VerticalAlignment.Stretch }, 900);
        app.Find(Role.TextBox, "MinWidth").Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("120");
        app.PressKey(Key.Enter);
        Assert.AreEqual(120, button.MinWidth);
        app.Find(Role.Button, "Reset MinWidth").Click();
        Assert.IsFalse(width.IsChanged);

        // Yes, no, or no value.
        app.Find(Role.ComboBox, "IsChecked").Click();
        app.Find(Role.ListItem, "Yes").Click();
        Assert.IsTrue(button.IsChecked);
        app.Find(Role.Button, "Reset IsChecked").Click();
        Assert.IsNull(button.IsChecked);

        // No value, as a word and not as "NaN".
        var field = app.Find(Role.TextBox, "Width");
        Assert.IsTrue(string.IsNullOrEmpty(field.Node.Value), field.Node.Value);
        field.Focus();
        app.Type("200");
        app.PressKey(Key.Enter);
        Assert.AreEqual(200, button.Width);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.PressKey(Key.Delete);
        app.PressKey(Key.Enter);
        Assert.IsTrue(double.IsNaN(button.Width), "An empty field is no value.");

        app.Find(Role.Switch, "IsEnabled").Click();
        Assert.IsFalse(button.IsEnabled);
        app.Find(Role.ComboBox, "HorizontalAlignment").Click();
        app.Find(Role.ListItem, "End").Click();
        Assert.AreEqual(HorizontalAlignment.End, button.HorizontalAlignment);
    }

    [TestMethod]
    public void WhatFollowsAFunction_IsATextInTheGridToo()
    {
        var isOn = new State<bool>(true);
        var button = new Button("Save").IsEnabled(() => isOn.Value);
        var property = PropertyList.Of(button).Single(static property => property.Name == "IsEnabled");
        Assert.IsTrue(property.IsReadOnly);
        using var app = Show(new PropertyGrid(property));
        Assert.IsTrue(app.Exists(Role.Text, "Yes"));
        app.Run(() => isOn.Value = false);
        Assert.IsTrue(app.Exists(Role.Text, "No"));
    }

    [TestMethod]
    public void ASecret_HasNoProperties()
    {
        Assert.IsEmpty(PropertyList.Of(new PasswordBox()));
        Assert.IsNotEmpty(PropertyList.Of(new TextBox()));
        Assert.ThrowsExactly<ArgumentNullException>(static () => PropertyList.Of(null!));
    }

    [TestMethod]
    public void EachControl_ShowsItsProperties()
    {
        Func<Visual>[] controls =
        [
            static () => new TextBlock("Text"), static () => new CheckBox("Check"), static () => new Slider(.5), static () => new NumberBox<double>(4.5), static () => new Select<string>("One", "One", "Two"),
            static () => new ScrollViewer(new Plate()), static () => new Splitter(new Plate(), new Plate()), static () => new Collapsible("Title", static () => new Plate()), static () => new Rule(), static () => new VStack(),
        ];
        foreach (var create in controls)
        {
            var visual = create();
            using var app = Show(new HStack(visual.With(static visual => visual.MaxWidth = 100), new PropertyGrid(PropertyList.Of(visual)).Grow(1)) { VerticalAlignment = VerticalAlignment.Stretch }, 3000);
            Assert.IsTrue(app.Exists(Role.Switch, "IsEnabled"), visual.GetType().Name);
            var tree = app.GetTree();
            Assert.IsFalse(tree.Contains("NaN", StringComparison.Ordinal) || tree.Contains("\"null\"", StringComparison.Ordinal), tree);
        }
    }

    [TestMethod]
    public void ARemoteValue_IsWrittenWhenItIsFinished_OrSaysWhyNot()
    {
        var width = new State<string?>("100");
        var written = new List<string?>();
        var grid = new PropertyGrid(new RemoteProperty("Width", () => width.Value, text =>
        {
            written.Add(text);
            if (!int.TryParse(text, out _))
            {
                return Task.FromResult<string?>("It is no number.");
            }

            width.Value = text;
            return Task.FromResult<string?>(null);
        }) { Default = "100" });
        using var app = Show(grid);
        app.Find(Role.TextBox, "Width").Focus();
        app.PressKey(Key.End);
        app.Type("5x");
        Assert.IsEmpty(written, "Not with each key.");
        app.PressKey(Key.Enter);
        app.Turn();
        CollectionAssert.AreEqual(new[] { "1005x" }, written);
        Assert.IsTrue(app.GetTree().Contains("It is no number.", StringComparison.Ordinal), app.GetTree());
        app.PressKey(Key.Backspace);
        Assert.IsFalse(app.GetTree().Contains("It is no number.", StringComparison.Ordinal), "Somebody corrects it.");
        app.PressKey(Key.Enter);
        app.Turn();
        Assert.AreEqual("1005", width.Value);

        // The other side changes it.
        app.Run(() => width.Value = "7");
        Assert.AreEqual("7", app.Find(Role.TextBox, "Width").Node.Value);
        app.Find(Role.Button, "Reset Width").Click();
        app.Turn();
        Assert.AreEqual("100", width.Value);
        Assert.AreEqual("100", app.Find(Role.TextBox, "Width").Node.Value);
    }

    [TestMethod]
    [DataRow(FlowDirection.LeftToRight)]
    [DataRow(FlowDirection.RightToLeft)]
    public void TheLineBetweenNamesAndValues_Moves(FlowDirection direction)
    {
        var grid = Create();
        using var app = Show(grid);
        app.Run(() => app.Window.FlowDirection = direction);
        var isMirrored = direction == FlowDirection.RightToLeft;
        var before = app.Find(Role.NumberBox, "Memory").Bounds;
        var line = isMirrored ? before.Right + 6 : before.Left - 6;
        app.MovePointer(new PointF64(line, before.Top + 5));
        Assert.AreEqual(CursorShape.ResizeHorizontal, app.Cursor);
        Send(app, InputEventKind.PointerPressed, line, before.Top + 5);
        app.MovePointer(new PointF64(line + (isMirrored ? -40 : 40), before.Top + 5));
        var after = app.Find(Role.NumberBox, "Memory").Bounds;
        Assert.AreEqual(before.Width - 40, after.Width, 1.01, "It is there in the next frame.");
        Assert.AreEqual(after.Width, app.Find(Role.TextBox, "Title").Bounds.Width, .01, "All rows move.");

        // Both sides keep some room.
        app.MovePointer(new PointF64(isMirrored ? -500 : 900, before.Top + 5));
        Assert.IsTrue(app.Find(Role.NumberBox, "Memory").Bounds.Width > 20);
        Send(app, InputEventKind.PointerReleased, isMirrored ? -500 : 900, before.Top + 5);

        // The keys go the same way as the eye.
        var share = grid.NameShare;
        app.Find(Role.Splitter).Focus();
        app.PressKey(isMirrored ? Key.Right : Key.Left);
        Assert.IsTrue(grid.NameShare < share, $"{grid.NameShare} after {share}");
    }

    [TestMethod]
    public void OtherProperties_KeepTheRowsThatAreStillThere()
    {
        var title = new TextProperty("Title", _title);
        var list = new BindableList<Property> { title };
        using var app = Show(new PropertyGrid(list));
        app.Find(Role.TextBox, "Title").Focus();
        app.Type("A");
        app.Run(() => list.Insert(0, new SwitchProperty("Restart", _restarts)));
        Assert.IsTrue(app.Exists(Role.Switch, "Restart"));
        Assert.IsTrue(app.Find(Role.TextBox, "Title").IsFocused);
        app.Run(() => list.Remove(title));
        Assert.IsFalse(app.Exists(Role.TextBox, "Title"));
    }

    private PropertyGrid Create() => new(
        new NumberProperty<int>("Memory", _memory) { Group = "Limits", Unit = "MiB", Default = 64, Help = "Above it the service ends." },
        new NumberProperty<int>("Processor", _processor) { Group = "Limits", Unit = "%" },
        new TextProperty("Title", _title) { Default = "Mixer" },
        new SwitchProperty("Restart", _restarts) { Group = "Start", Default = false },
        new ChoiceProperty<Density>("Density", _density, Density.Compact, Density.Regular) { Group = "Start" },
        new Property<int>("Port", new State<int>(80), static port => new TextBox<int>(static (string text, out int value) => int.TryParse(text, CultureInfo.InvariantCulture, out value), static value => value.ToString(CultureInfo.InvariantCulture), 0).Value(port)) { Group = "Start" },
        new Property<string>("Path", new Computed<string>(() => $"/srv/{_title.Value}"), static _ => new Plate()) { Group = "Start" });

    private static PropertyGrid Grid(TestApplication app) => app.Find<PropertyGrid>().Visual;

    private static void Send(TestApplication app, InputEventKind kind, double x, double y) => app.Send(new InputEvent { Kind = kind, Position = new PointF64(x, y), Button = PointerButton.Left });

    private static TestApplication Show(Visual content, double height = 420) => new(() => new Window("Test") { Width = 360, Height = height, Content = content }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows });
}
