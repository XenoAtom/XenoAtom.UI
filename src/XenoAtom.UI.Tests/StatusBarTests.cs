// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class StatusBarTests
{
    [TestMethod]
    public void Items_SayTheirStateAndRunTheirCommand()
    {
        var (count, failed) = (0, new State<int>(1));
        var show = new Command("Show what has failed", () => count++);
        var bar = new StatusBar(new StatusItem("45 running") { Lamp = LampState.Ok }, new StatusItem(show) { Lamp = LampState.Fault }.Text(() => $"{failed.Value} failed"))
            .End(new StatusItem("MEM") { Value = "412", Unit = "MiB" });
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 100, Content = bar });
        Assert.IsNotNull(app.Find(Role.Status, "45 running"));
        Assert.IsNotNull(app.Find(Role.Status, "MEM 412 MiB"));
        app.Find(Role.Button, "1 failed").Click();
        Assert.AreEqual(1, count);
        failed.Value = 2;
        app.Turn();
        app.Find(Role.Button, "2 failed").Click();
        Assert.AreEqual(2, count);
    }

    [TestMethod]
    public void NarrowBar_DropsTheKeysFirst_ThenTheEnd_ThenTheStart()
    {
        var width = new State<double>(600);
        var bar = new StatusBar(new StatusItem("One") { Name = "One" }, new StatusItem("Two") { Name = "Two" }) { ShowsKeys = true }.End(new StatusItem("Three") { Name = "Three" }, new StatusItem("Four") { Name = "Four" });
        using var app = new TestApplication(() => new Window("Test") { Width = 700, Height = 100, Content = new VStack(new HStack(bar.Grow(1)).Width(() => width.Value)) }
            .Commands(new Command("Save", static () => { }) { Gesture = KeyGesture.Primary(Key.S), Importance = CommandImportance.High }, new Command("Find", static () => { }) { Gesture = KeyGesture.Primary(Key.F), Importance = CommandImportance.High }));
        var seen = new List<string>();
        for (; width.Value > 0; width.Value -= 4)
        {
            app.Turn();
            var shown = GetShown(bar);
            if (seen is not [.., var last] || last != shown)
            {
                seen.Add(shown);
            }
        }

        Assert.AreEqual("One Two Save Find Three Four; One Two Save Three Four; One Two Three Four; One Two Three; One Two; One; ", string.Join("; ", seen));
    }

    [TestMethod]
    public void Keys_AreThoseOfThePlaceWithTheKeyboard()
    {
        var isOn = new State<bool>(true);
        var bar = new StatusBar { ShowsKeys = true };
        var (first, second) = (new TextBox { Name = "First" }, new TextBox { Name = "Second" });
        first.Commands(new Command("Send", static () => { }) { Gesture = KeyGesture.Primary(Key.Enter), Importance = CommandImportance.High, CanExecute = () => isOn.Value });
        second.Commands(new Command("Low", static () => { }) { Gesture = KeyGesture.Primary(Key.L) });
        using var app = new TestApplication(() => new Window("Test") { Width = 600, Height = 200, Content = new VStack(first, second, bar) }
            .Commands(new Command("Save", static () => { }) { Gesture = KeyGesture.Primary(Key.S), Importance = CommandImportance.High }));
        app.Turn();
        first.Focus();
        app.Turn();
        Assert.AreEqual("Send Save", GetShown(bar));
        isOn.Value = false;
        app.Turn();
        Assert.AreEqual("Save", GetShown(bar));
        isOn.Value = true;
        second.Focus();
        app.Turn();
        Assert.AreEqual("Save", GetShown(bar));
        first.Focus();
        app.Turn();

        // Who goes to the bar with Tab still finds the command of the field.
        app.PressKey(Key.Tab);
        app.PressKey(Key.Tab);
        app.Turn();
        Assert.IsTrue(bar.IsSelfOrAround(app.Window.FocusedVisual!));
        bar.ShowsKeys = false;
        app.Turn();
        Assert.AreEqual("", GetShown(bar));
    }

    [TestMethod]
    public void Values_ThatChange_AllocateNoVisuals()
    {
        var value = new State<string>("1");
        var item = new StatusItem("MEM").Value(() => value.Value);
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 100, Content = new StatusBar(item) });
        var content = item.ContentPart;
        value.Value = "2";
        app.Turn();
        Assert.AreSame(content, item.ContentPart);
        Assert.IsNotNull(app.Find(Role.Status, "MEM 2"));
    }

    [TestMethod]
    [DataRow(KeyboardStyle.Windows, "Ctrl K then Ctrl S")]
    [DataRow(KeyboardStyle.Mac, "⌘ K then ⌘ S")]
    public void Caps_AreThoseOfTheKeyboard(KeyboardStyle style, string expected)
    {
        var caps = new KeyCap(KeyGesture.Primary(Key.K).Then(KeyGesture.Primary(Key.S)));
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 100, Content = caps }, new TestOptions { KeyboardStyle = style });
        Assert.AreEqual(expected, string.Join(' ', caps.Parts.ToArray().Select(static part => ((TextBlock)part).Text)));
        Assert.AreEqual("then", ((TextBlock)caps.ThenPart!).Text);
        Assert.IsNotNull(app.Find(Role.Text, caps.Keys.ToString(style)));
    }

    [TestMethod]
    public void Caps_InAnotherLanguage()
    {
        var caps = new KeyCap(KeyGesture.Primary(Key.Delete).Then(new KeyGesture(Key.S)));
        using var app = new TestApplication(() =>
        {
            Application.Current.Use(new GermanStrings());
            return new Window("Test") { Width = 400, Height = 100, Content = caps };
        }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows });
        Assert.AreEqual("Strg Entf dann S", string.Join(' ', caps.Parts.ToArray().Select(static part => ((TextBlock)part).Text)));
    }

    [TestMethod]
    public void Bar_KeepsTheContract() => ControlContract.Verify(static () => new StatusBar(new StatusItem("45 running")).End(new StatusItem("MEM") { Value = "412" }));

    [TestMethod]
    public void Item_KeepsTheContract() => ControlContract.Verify(static probe =>
    {
        // The check turns the item itself off, and not its command.
        var item = new StatusItem(new Command("Show", probe.Acted));
        item.Bind.IsEnabled.Unbind();
        return item;
    });

    [TestMethod]
    public void Caps_KeepTheContract() => ControlContract.Verify(static () => new KeyCap(KeyGesture.Primary(Key.K)));

    [TestMethod]
    public void Bar_LooksLikeTimbre() => StateSheet.Capture(
        static () => new StatusBar(
            new StatusItem("45 running") { Lamp = LampState.Ok },
            new StatusItem("1 updating") { Lamp = LampState.Busy },
            new StatusItem(new Command("1 failed", static () => { })) { Lamp = LampState.Fault, Name = "Failed" })
        { Width = 480 }.End(new StatusItem("MEM") { Value = "412", Unit = "MiB" }, new StatusItem("21:47")),
        new StateSheetOptions { States = [ControlState.Normal, new ControlState("Hovered", static (app, _) => app.Find(Role.Button, "Failed").Hover()), ControlState.Disabled] }).Verify();

    [TestMethod]
    public void Caps_LookLikeTimbre() => StateSheet.Capture(
        static () => new HStack(new KeyCap(KeyGesture.Primary(Key.K)), new KeyCap(KeyGesture.Primary(Key.F, KeyModifiers.Alt)), new KeyCap(KeyGesture.Primary(Key.K).Then(new KeyGesture(Key.S)))) { Spacing = 20 },
        new StateSheetOptions { States = [ControlState.Normal, ControlState.Disabled] }).Verify();

    private static string GetShown(StatusBar bar)
    {
        var items = new List<string>();
        Visit(bar);
        return string.Join(' ', items);

        void Visit(Visual visual)
        {
            foreach (var child in visual.UntrackedChildren)
            {
                if (child is StatusItem item)
                {
                    if (item.IsEffectivelyVisible && item.Size.Width > 0)
                    {
                        items.Add(item.Text!);
                    }
                }
                else
                {
                    Visit(child);
                }
            }
        }
    }

    private sealed class GermanStrings : UIStrings
    {
        public override string ThenKey => "dann";

        public override string GetKeyName(string name) => name switch { "Ctrl" => "Strg", "Del" => "Entf", _ => name };
    }
}
