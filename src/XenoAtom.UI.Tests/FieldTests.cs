// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A label, a control, and what helps or is wrong. Tools see one thing.</summary>
[TestClass]
public sealed class FieldTests
{
    /// <summary>The label of an outer field is measured before the wider one in it.</summary>
    [TestMethod]
    [DataRow("City", true)]
    [DataRow("City of the company", false)]
    public void ALabelInAnotherField_CanBeTheWidest(string label, bool isRequired)
    {
        var inner = new Field(label, new TextBox()) { IsRequired = isRequired };
        var outer = new Field("City", new VStack(inner));
        using var app = TestApplication.Show(new Form(outer));
        app.Turn();
        Assert.AreEqual(inner.Content!.Position.X, outer.Content!.Position.X);
    }

    [TestMethod]
    public void Field_KeepsTheContract()
    {
        var options = new ContractOptions { Change = static field => ((Field)field).Help = ((Field)field).Help == "One" ? "Another" : "One" };
        ControlContract.Verify(static () => new Field("Port", TextBox.For<int>().Validate(static port => port > 9 ? "Use a number up to 9." : null)) { Help = "The server listens here" }, options);
        ControlContract.Verify(static () => new Field("Password", new PasswordBox().Validate(static password => password.Length > 0 ? $"Not {password.ToString()}, please." : null)), options.Skip(ContractCheck.Reload, "A password is never kept."));
        ControlContract.Verify(static () => new Field("Sound", new CheckBox("Play a sound")) { Help = "For each message" }, options);
        ControlContract.Verify(static () => new Form(new Field("Name", new TextBox()), new Field("A long name", new TextBox())), new ContractOptions
        {
            Change = static form => ((Form)form).Spacing = ((Form)form).Spacing == 8 ? 12 : 8,
        });
    }

    [TestMethod]
    public void Form_LooksLikeTimbre() => StateSheet.Capture(
        static () => new Form(
            new Field("Name", new TextBox { Text = "cedar" }) { Help = "Other machines see this name" },
            new Field("Port", TextBox.For<int>().Value(70000).Validate(static port => port is < 1 or > 65535 ? "Use a number from 1 to 65535" : null)) { Help = "It is not seen" },
            new Field("Sound", new CheckBox("For each message")),
            new Field("Rate", new ProgressBar { Name = "Rate" }.Value(.4)),
            new Field("Several lines of a label", new Button("Built-in speakers"))) { Width = 420 },
        new StateSheetOptions
        {
            Scale = 1,
            Densities = [Density.Regular],
            Themes = [Theme.Nocturne, Theme.Aubade, Theme.Marcato, Theme.Aubade with { TextScale = 2 }],
            Skins = [Skin.Default, new DraftSkin()],
            States = [ControlState.Normal, ControlState.Disabled],
        }).Verify();

    [TestMethod]
    public void ASwitchWithoutAText_HasTheLabelAsItsName()
    {
        var hasText = new State<bool>(false);
        using var app = TestApplication.Show(new Form(
            new Field("Network", new Switch()) { Help = "Others find this machine", Error = "There is no network." },
            new Field("Backup", new CheckBox()),
            new Field("Sound", new If(() => hasText.Value, static () => new Switch("For each message"), static () => new Switch()))));
        app.ExpectTree("""
            Window "Test"
              Switch "Network" = off (Invalid) error "There is no network." help "Others find this machine"
              CheckBox "Backup" = off
              Switch "Sound" = off
            """);
        hasText.Value = true;
        app.Turn();
        app.ExpectTree("""
            Window "Test"
              Switch "Network" = off (Invalid) error "There is no network." help "Others find this machine"
              CheckBox "Backup" = off
              Group "Sound"
                Switch "For each message" = off
            """);
    }

    [TestMethod]
    public void Tools_SeeTheControlWithItsLabel()
    {
        var port = new State<int>(5432);
        var help = new State<string?>("The server listens here");
        var error = new State<string?>(null);
        var label = new State<string?>("Port");
        using var app = TestApplication.Show(new Form(
            new Field(null, TextBox.For<int>().Value(port).Validate(static port => port > 65535 ? "Use a number up to 65535." : null)).Label(() => label.Value).Help(() => help.Value),
            new Field("Password", new PasswordBox()),
            new Field("Own name", new TextBox { Name = "Host" }),
            new Field("Sound", new CheckBox("Play a sound")) { Help = "For each message" }.Error(() => error.Value),
            new Field("Size", new HStack(new TextBox { Name = "Width" }, "x", new TextBox { Name = "Height" })),
            new Field("Mode", new If(() => port.Value > 0, static () => new RadioGroup<int>(new RadioButton<int>(0, "Slow"), new RadioButton<int>(1, "Fast")))),
            new Field { Content = new Button("Save") }));
        app.ExpectTree("""
            Window "Test"
              TextBox "Port" = "5432" help "The server listens here"
              PasswordBox "Password" = ""
              TextBox "Host" = ""
              Group "Sound" help "For each message"
                CheckBox "Play a sound" = off
              Group "Size"
                TextBox "Width" = ""
                Text "x"
                TextBox "Height" = ""
              RadioGroup "Mode"
                RadioButton "Slow", 1 of 2 (Selected)
                RadioButton "Fast", 2 of 2
              Button "Save"
            """);

        // The one that was found stays the same while all that is said about it changes.
        var box = app.Find(Role.TextBox, "Port");
        box.Focus();
        box.Fill("70000");
        Assert.AreEqual("Use a number up to 65535.", box.Error);
        Assert.IsTrue(box.IsFocused && box.States.HasFlag(SemanticStates.Invalid));
        var number = box.Number;
        (label.Value, help.Value, error.Value) = ("Gate", null, "Choose one.");
        app.Turn();
        var renamed = app.Find(Role.TextBox, "Gate");
        Assert.AreEqual((number, null, true), (renamed.Number, renamed.Help, renamed.IsFocused));
        Assert.AreEqual("Choose one.", app.Find(Role.Group, "Sound").Error);
        renamed.Fill("80");
        Assert.AreEqual((80, null), (port.Value, renamed.Error));
    }

    [TestMethod]
    public void Labels_HaveOneWidth()
    {
        var label = new State<string?>("A very long label");
        var boxes = Enumerable.Range(0, 5).Select(static _ => new TextBox()).ToArray();
        var longest = new Field(null, boxes[1]).Label(label);
        var inGroup = new Field("A label in a group", boxes[2]);
        var form = new Form(new Field("A", boxes[0]), longest, new Group("Group", new VStack(inGroup, new Field { Content = boxes[3] })), new Field("Bb", boxes[4]));
        using var app = new TestApplication(() => new Window("Form") { Width = 500, Height = 400, Content = form }, scale: 1);
        ExpectColumn(inGroup);
        inGroup.Label = "C";
        app.Turn();
        ExpectColumn(longest);
        label.Value = "Short";
        app.Turn();
        ExpectColumn(longest);
        label.Value = "Another very, very long label";
        app.Turn();
        ExpectColumn(longest);
        var before = GetLeft(boxes[0]);
        form.Remove(longest);
        app.Turn();
        Assert.IsLessThan(before, GetLeft(boxes[0]));
        Assert.HasCount(1, new[] { boxes[0], boxes[2], boxes[3], boxes[4] }.Select(GetLeft).Distinct());

        void ExpectColumn(Field widest)
        {
            var left = GetLeft(boxes[0]);
            Assert.IsTrue(boxes.All(box => GetLeft(box) == left), string.Join(", ", boxes.Select(GetLeft)));
            Assert.AreEqual(left - 12, Math.Ceiling(widest.LabelPart.Position.X + widest.LabelPart.Size.Width));
        }

        static double GetLeft(Visual visual) => visual.GetPositionInWindow().X;
    }

    [TestMethod]
    public void ErrorInThePlaceOfTheHelp_MovesNothing()
    {
        var box = new TextBox().Validate(static text => text.Length == 0 ? "Write a name." : null);
        var form = new Form(new Field("Name", box) { Help = "Others see it" }, new Field("Port", new TextBox()));
        using var app = TestApplication.Show(form);
        var size = form.Size;
        app.Find(Role.TextBox, "Name").Fill("cedar");
        Assert.AreEqual(size, form.Size);
        app.Find(Role.TextBox, "Name").Fill("");
        Assert.AreEqual(size, form.Size);
    }

    [TestMethod]
    [DataRow(500, false)]
    [DataRow(262, false, DisplayName = "Just enough")]
    [DataRow(230, true)]
    [DataRow(20, true)]
    [DataRow(0, true)]
    public void NarrowForm_HasTheLabelsAbove(double width, bool isAbove)
    {
        var (box, check) = (new TextBox { MinWidth = 90 }, new CheckBox());
        var fields = new[] { new Field("Name of a host", box) { Help = "And a help text that needs a lot of room, too" }, new Field("Port", check) };
        using var app = new TestApplication(() => new Window("Form") { Width = 600, Height = 900, Content = new Form(fields) { Width = width } }, scale: 1);
        foreach (var (field, control) in fields.Zip(new Visual[] { box, check }))
        {
            var label = field.LabelPart;
            Assert.AreEqual(isAbove, control.Position.Y >= label.Position.Y + label.Size.Height, control.ToString());
            Assert.IsLessThanOrEqualTo(field.Size.Height, control.Position.Y + control.Size.Height);
            Assert.AreEqual(isAbove, control.Position.X == 0);
        }

        Assert.IsGreaterThanOrEqualTo(90, box.Size.Width);
        Assert.IsGreaterThanOrEqualTo(fields[0].Position.Y + fields[0].Size.Height, fields[1].Position.Y);
        Assert.IsLessThanOrEqualTo(fields[0].Size.Height, fields[0].NotePart.Position.Y + fields[0].NotePart.Size.Height);
    }

    [TestMethod]
    public void FieldThatIsNotStretched_HasRoomForItsLabel()
    {
        // Its answer for a lot of room must be right for the width that it then gets.
        var field = new Field("Port", new CheckBox()) { HorizontalAlignment = HorizontalAlignment.Start };
        using var app = TestApplication.Show(new HStack(field));
        Assert.IsGreaterThan(0, field.Content!.Position.X);
        Assert.IsLessThanOrEqualTo(field.Size.Height, field.Content.Position.Y + field.Content.Size.Height);
    }

    [TestMethod]
    public void ClickOnTheLabel_GoesToTheControl()
    {
        var (box, off) = (new TextBox(), new TextBox { IsEnabled = false });
        var (field, other) = (new Field("Name", box) { Help = "Help" }, new Field("Off", off));
        using var app = TestApplication.Show(new Form(field, other));
        app.Activate();
        Click(field.NotePart);
        Assert.IsNull(app.Window.FocusedVisual);
        Click(field.LabelPart);
        Assert.AreEqual(box, app.Window.FocusedVisual);
        app.Type("cedar");
        Assert.AreEqual("cedar", box.Text);
        Click(other.LabelPart);
        Assert.AreEqual(box, app.Window.FocusedVisual);

        void Click(Visual visual)
        {
            var place = visual.GetPositionInWindow();
            var center = new PointF64(place.X + (visual.Size.Width / 2), place.Y + (visual.Size.Height / 2));
            app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = center, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
            app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = center, Button = PointerButton.Left });
        }
    }

    [TestMethod]
    public void ErrorThatQuotesAPassword_IsNowhere()
    {
        const string secret = "hunter2hunter";
        var field = new Field("Password", new PasswordBox().Validate(static password => password.Length > 0 ? $"{password.ToString()} is known to everybody." : null));
        using var app = TestApplication.Show(new Form(field));
        var box = app.Find(Role.PasswordBox, "Password");
        box.Fill(secret);
        Assert.IsNotNull(box.Error);
        Assert.DoesNotContain(secret, app.GetTree());
        var place = field.NotePart.GetPositionInWindow();
        var region = RectF64.FromSize(place.X, place.Y, field.NotePart.Size.Width, field.NotePart.Size.Height);
        var (covered, open) = (app.Capture(new CaptureOptions { Region = region }), app.Capture(new CaptureOptions { Region = region, ShowSecrets = true }));
        Assert.IsFalse(BitmapComparison.Compare(covered, open).IsEqual, "The error is seen in the picture.");
        field.Error = $"{secret}!";
        app.Turn();
        Assert.DoesNotContain(secret, box.Error!);
        Assert.DoesNotContain(secret, app.GetTree());
    }
}
