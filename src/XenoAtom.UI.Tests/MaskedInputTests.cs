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

/// <summary>A field for a text with a fixed form.</summary>
[TestClass]
public sealed class MaskedInputTests
{
    private const string Serial = ">AAAA-AAAA-AAAA", Address = "099.099.099.099";

    [TestMethod]
    public void MaskedInput_KeepsTheContract() => ControlContract.Verify(
        static probe => new MaskedInput(Serial) { Name = "Serial number" }.OnCommitted(probe.Acted),
        new ContractOptions { Change = static control => ((MaskedInput)control).Text = ((MaskedInput)control).Text == "A" ? "B" : "A" });

    [TestMethod]
    public void MaskedInput_LooksLikeTimbre() => StateSheet.Capture(static () => new MaskedInput(Serial) { Name = "Serial number", Width = 210 }, new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Focused", static (_, field) => field.Focus()),
            new("In work", static (app, field) =>
            {
                field.Focus();
                app.Type("kx40b");
            }),
            new("Incomplete", static (app, _) => app.Find<MaskedInput>().Visual.Text = "KX40-B"),
            new("Complete", static (app, _) => app.Find<MaskedInput>().Visual.Text = "KX40-B7Q2-9MTA"),
        ],
    }).Verify();

    /// <summary>The separators come by themselves, and what does not fit is not written.</summary>
    [TestMethod]
    public void Typing_WritesTheSeparators()
    {
        using var app = Show(new MaskedInput(Serial) { Name = "Serial number" }, out var field);
        app.Type("ab1 2-c");
        Assert.AreEqual("AB12-C", field.Text);
        app.Type("d34ef56gh");
        Assert.AreEqual("AB12-CD34-EF56", field.Text);
        Assert.IsTrue(field.IsComplete);
        app.PressKey(Key.Home);
        app.Type("x");
        Assert.AreEqual("AB12-CD34-EF56", field.Text);
        app.PressKey(Key.Delete);
        app.Type("x");
        Assert.AreEqual("XB12-CD34-EF56", field.Text);
    }

    [TestMethod]
    public void MaxLength_CountsTheSeparators()
    {
        using var app = Show(new MaskedInput("00-00") { Name = "Code", MaxLength = 3 }, out var field);
        app.Type("123");
        Assert.AreEqual("12", field.Text);
    }

    /// <summary>Of a text that is too long with its separators, as much is taken as there is room for.</summary>
    [TestMethod]
    [DataRow(4, "1234", "12-3")]
    [DataRow(2, "1234", "12")]
    [DataRow(4, "12-34", "12-3")]
    public void MaxLength_TakesThePartOfAPasteThatFits(int maxLength, string pasted, string expected)
    {
        using var app = Show(new MaskedInput("00-00") { Name = "Code", MaxLength = maxLength }, out var field);
        app.System.Clipboard.Text = pasted;
        app.PressKey(Key.V, KeyModifiers.Control);
        app.Turn();
        Assert.AreEqual(expected, field.Text);

        // Without room nothing changes.
        app.PressKey(Key.V, KeyModifiers.Control);
        app.Turn();
        Assert.AreEqual(expected, field.Text);
    }

    /// <summary>A mask can begin with a digit of its own. The app has only the signs of the user, also when they begin with the same digit.</summary>
    [TestMethod]
    public void AMaskThatBeginsWithADigit_IsWrittenSignBySign()
    {
        var code = new State<string>("");
        using var app = Show(new MaskedInput(@"\100") { Name = "Code", KeepsSeparators = false }.Text(code), out var field);
        app.Type("1");
        app.Type("2");
        Assert.AreEqual(("2", "12"), (code.Value, app.Find(Role.TextBox, "Code").Value));
        app.Type("3");
        Assert.AreEqual(("23", "123", true), (code.Value, app.Find(Role.TextBox, "Code").Value, field.IsComplete));
        code.Value = "12";
        app.Turn();
        Assert.AreEqual(("112", true), (app.Find(Role.TextBox, "Code").Value, field.IsComplete));
    }

    /// <summary>A key that deletes goes over a separator, and never stands still before one.</summary>
    [TestMethod]
    public void Deleting_GoesOverTheSeparators()
    {
        using var app = Show(new MaskedInput(Serial) { Name = "Serial number", Text = "AB12-CD34" }, out var field);
        app.PressKey(Key.Home);
        for (var i = 0; i < 4; i++)
        {
            app.PressKey(Key.Right);
        }

        app.PressKey(Key.Delete);
        Assert.AreEqual("AB12-CD34", field.Text);
        app.PressKey(Key.Delete);
        Assert.AreEqual("AB12-D34", field.Text);
        app.PressKey(Key.Backspace);
        Assert.AreEqual("AB12-D34", field.Text);
        app.PressKey(Key.Backspace);
        Assert.AreEqual("AB1D-34", field.Text);
        for (var i = 0; i < 10; i++)
        {
            app.PressKey(Key.End);
            app.PressKey(Key.Backspace);
        }

        Assert.AreEqual("", field.Text);
    }

    /// <summary>The letters of a word are one step, with the separators in it.</summary>
    [TestMethod]
    public void Undo_TakesAllBack()
    {
        using var app = Show(new MaskedInput(Serial) { Name = "Serial number" }, out var field);
        app.Type("ab12cd");
        Assert.AreEqual("AB12-CD", field.Text);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("", field.Text);
        app.PressKey(Key.Y, KeyModifiers.Control);
        Assert.AreEqual("AB12-CD", field.Text);
        app.Type("e");
        Assert.AreEqual("AB12-CDE", field.Text);
    }

    [TestMethod]
    [DataRow(Address, "192,168,1,20\n", "192.168.1.20")]
    [DataRow(@"+\4\9 0000 099999", "+49 (30) 1234567", "+49 3012 34567")]
    [DataRow("HH:HH:HH", "0a-1b-2c-3d", "0a:1b:2c")]
    public void APaste_KeepsWhatFits(string mask, string text, string expected)
    {
        using var app = Show(new MaskedInput(mask) { Name = "Field" }, out var field);
        app.System.Clipboard.Text = text;
        app.PressKey(Key.V, KeyModifiers.Control);
        app.Turn();
        Assert.AreEqual(expected, field.Text);
    }

    /// <summary>Something is missing: this is an error only once somebody has left the field.</summary>
    [TestMethod]
    public void AnIncompleteText_IsAnErrorAfterwards()
    {
        var left = 0;
        using var app = Show(new MaskedInput(Address) { Name = "Address" }.OnCommitted(_ => left++), out var field);
        Assert.IsNull(field.Error);
        app.Type("10.0.0");
        Assert.AreEqual((null, false), (field.Error, field.IsComplete));
        app.PressKey(Key.Tab);
        Assert.AreEqual((1, "Something is missing"), (left, field.Error));
        Assert.AreEqual("Something is missing", app.Find(Role.TextBox, "Address").Error);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        app.PressKey(Key.End);
        app.Type(".");
        Assert.IsNull(field.Error);
        app.Type("7");
        app.PressKey(Key.Tab);
        Assert.AreEqual(("10.0.0.7", null, true), (field.Text, field.Error, field.IsComplete));
    }

    [TestMethod]
    public void WithoutSeparators_TheAppGetsOnlyTheSigns()
    {
        var phone = new State<string>("0301234567");
        using var app = Show(new MaskedInput("(000) 000-0000") { Name = "Phone", KeepsSeparators = false }.Text(phone), out var field);
        Assert.AreEqual(("(030) 123-4567", true), (app.Find(Role.TextBox, "Phone").Value, field.IsComplete));
        app.PressKey(Key.End);
        app.PressKey(Key.Backspace);
        Assert.AreEqual("030123456", phone.Value);
        phone.Value = "040";
        app.Turn();
        Assert.AreEqual("(040", app.Find(Role.TextBox, "Phone").Value);
        app.PressKey(Key.End);
        app.Type("5");
        Assert.AreEqual(("0405", "(040) 5"), (phone.Value, app.Find(Role.TextBox, "Phone").Value));
    }

    [TestMethod]
    [DoNotParallelize]
    public void AKey_AllocatesNothing()
    {
        using var app = Show(new MaskedInput(Serial) { Name = "Serial number", Text = "AB12-CD3" }, out _, new TestOptions { Features = PlatformFeatures.SeveralWindows | PlatformFeatures.TextInput });
        app.PressKey(Key.End);
        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.Type("x");
            app.PressKey(Key.Backspace);
        }));
    }

    private static TestApplication Show(MaskedInput create, out MaskedInput field, TestOptions? options = null)
    {
        field = create;
        var app = TextFieldTests.Start(new VStack(create, new Button("After")), (options ?? new TestOptions()) with { KeyboardStyle = KeyboardStyle.Windows });
        app.PressKey(Key.Tab);
        return app;
    }
}
