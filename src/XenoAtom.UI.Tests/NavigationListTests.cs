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

/// <summary>The places of an app: one is open, with names or as a strip of icons.</summary>
[TestClass]
public sealed class NavigationListTests
{
    private static readonly string[] s_places = ["Overview", "Processes", "Services", "Disks", "Volumes", "Updates", "Settings"];

    private readonly State<string> _place = new("Overview");
    private readonly State<int> _updates = new(1234);

    [TestMethod]
    public void List_KeepsTheContract()
        => ControlContract.Verify(
            static probe => new NavigationList<string>("Overview", s_places) { Name = "Places", Height = 150, ItemIcon = static _ => Icons.Folder }.OnChosen(probe.Acted),
            new ContractOptions
            {
                Change = static control =>
                {
                    var list = (NavigationList<string>)control;
                    list.Value = list.Value == "Disks" ? "Services" : "Disks";
                },
            });

    [TestMethod]
    [DataRow("Names")]
    [DataRow("Icons")]
    public void List_LooksLikeTimbre(string name) => StateSheet.Capture(() => new NavigationListTests().Create(name == "Names", name == "Names" ? 190 : 44), new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Hovered", static (app, _) => app.Find(Role.ListItem, "Services").Hover()),
            new("With the keyboard", static (app, list) =>
            {
                list.Focus();
                app.PressKey(Key.Down);
            }),
            ControlState.Disabled,
            new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
        ],
    }).Verify(name);

    [TestMethod]
    public void Press_OpensAPlace()
    {
        var log = new List<string>();
        var list = Create().OnChosen(e => log.Add(e.Value));
        using var app = Show(list);
        app.Find(Role.ListItem, "Services").Click();
        Assert.AreEqual("Services", _place.Value);
        app.Find(Role.ListItem, "Services").Click();
        Assert.AreEqual("Services", string.Join(", ", log));
        AssertOpen(list, "Services");
    }

    [TestMethod]
    public void PressWithControl_KeepsOnePlaceOpen()
    {
        var log = new List<string>();
        var list = Create().OnChosen(e => log.Add(e.Value));
        using var app = Show(list);
        app.Run(() => list.Focus());
        app.PressKey(Key.Space, KeyModifiers.Control);
        AssertOpen(list, "Overview");
        Assert.AreEqual("Overview", _place.Value);
        Assert.IsEmpty(log);
    }

    [TestMethod]
    public void KeysAndLetters_OpenAtOnce()
    {
        var list = Create();
        using var app = Show(list);
        app.Run(() => list.Focus());
        app.PressKey(Key.Down);
        Assert.AreEqual("Processes", _place.Value);
        app.PressKey(Key.End);
        Assert.AreEqual("Settings", _place.Value);
        app.Type("vol");
        Assert.AreEqual("Volumes", _place.Value);
        AssertOpen(list, "Volumes");
    }

    [TestMethod]
    public void Value_MovesTheChoice_WithoutAnEventAndWithoutTheKeyboard()
    {
        var log = new List<string>();
        var list = Create().OnChosen(e => log.Add(e.Value));
        list.Height = 90;
        using var app = Show(list);
        app.Run(() => _place.Value = "Settings");
        app.FinishMotion();
        AssertOpen(list, "Settings");
        Assert.AreEqual("Settings", list.GetKey(list.CurrentIndex));
        Assert.IsTrue(app.Exists(Role.ListItem, "Settings"));
        Assert.IsFalse(list.HasKeyboard);
        Assert.IsEmpty(log);
        app.Run(() => _place.Value = "Nowhere");
        Assert.IsFalse(app.FindAll(Role.ListItem).Any(static row => row.IsSelected));
        Assert.IsEmpty(log);
    }

    [TestMethod]
    public void ABoundFunction_KeepsItsPlace_WhenTheAppStays()
    {
        string? wanted = null;
        var list = new NavigationList<string>("", s_places) { Name = "Places" }.Value(() => _place.Value).OnChosen(e => wanted = e.Value);
        using var app = Show(list);
        app.Find(Role.ListItem, "Disks").Click();
        Assert.AreEqual("Disks", wanted);
        AssertOpen(list, "Overview");
        app.Run(() => _place.Value = "Disks");
        AssertOpen(list, "Disks");
    }

    [TestMethod]
    public void Groups_ComeInTheOrderOfTheirPlaces()
    {
        using var app = Show(Create());
        var tops = new[] { "THIS COMPUTER", "Overview", "Services", "STORAGE", "Disks", "APP", "Settings" }.Select(name => app.FindAll(char.IsLower(name[1]) ? Role.ListItem : Role.Heading, name)[0].Bounds.Top).ToArray();
        CollectionAssert.AreEqual(tops.Order().ToArray(), tops);
    }

    [TestMethod]
    public void Filter_KeepsTheOpenPlace_WhenItIsNotThere()
    {
        var list = Create();
        using var app = Show(list);
        app.Run(() => list.ItemFilter = static name => name == "Disks");
        Assert.AreEqual(1, list.ItemCount);
        Assert.AreEqual("Overview", _place.Value);
        app.Run(() => list.ItemFilter = null);
        AssertOpen(list, "Overview");
        Assert.AreEqual("Overview", list.GetKey(list.CurrentIndex));
    }

    [TestMethod]
    public void Number_ChangesItsRow_AndAReaderHearsIt()
    {
        using var app = Show(Create());
        Assert.AreEqual(1234.ToString("N0", System.Globalization.CultureInfo.CurrentCulture), app.Find(Role.ListItem, "Updates").Value);
        app.Run(() => _updates.Value = 3);
        Assert.AreEqual("3", app.Find(Role.ListItem, "Updates").Value);
        Assert.IsNull(app.Find(Role.ListItem, "Disks").Value);
    }

    [TestMethod]
    public void WithoutNames_AHintHasTheName()
    {
        var names = new State<bool>(true);
        var list = Create().ShowsNames(names).HorizontalAlignment(HorizontalAlignment.Start);
        using var app = Show(list);
        var wide = list.Bounds.Width;
        app.Run(() => names.Value = false);
        Assert.IsLessThan(wide / 2, list.Bounds.Width);
        app.Find(Role.ListItem, "Services").Hover();
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.IsTrue(app.Exists(Role.Tooltip, "Services"));
        app.Run(() => names.Value = true);
        Assert.AreEqual(wide, list.Bounds.Width);
    }

    [TestMethod]
    public void AfterAReload_ThePlaceIsStillOpen()
    {
        var list = new NavigationList<string>("Overview", s_places);
        using var app = Show(list);
        app.Run(() => list.Value = "Disks");
        var next = new NavigationList<string>("Overview", s_places);
        app.Run(() => next.OnReloaded(list));
        Assert.AreEqual("Disks", next.Value);
    }

    [TestMethod]
    public void Moving_AllocatesNothing()
    {
        var list = Create();
        using var app = Show(list);
        app.Run(() => list.Focus());
        for (var i = 0; i < 4; i++)
        {
            app.PressKey(Key.Down);
            app.PressKey(Key.Up);
        }

        var bytes = app.Allocations(() =>
        {
            app.PressKey(Key.Down);
            app.PressKey(Key.Up);
        });
        Assert.AreEqual(0, bytes);
    }

    private static void AssertOpen(NavigationList<string> list, string place)
    {
        Assert.AreEqual(place, string.Join(", ", list.Selection.Keys));
    }

    private NavigationList<string> Create(bool names = true, double width = double.NaN) => new NavigationList<string>(_place, s_places)
    {
        Name = "Places",
        Width = width,
        MaxHeight = double.IsNaN(width) ? double.PositiveInfinity : 330,
        ShowsNames = names,
        ItemGroup = static name => name switch { "Disks" or "Volumes" => "Storage", "Updates" or "Settings" => "App", _ => "This computer" },
        ItemIcon = static name => name switch { "Overview" => Icons.Info, "Processes" => Icons.Code, "Disks" => Icons.Folder, "Settings" => Icons.Settings, "Updates" => Icons.Update, _ => null },
        ItemNumber = name => name switch { "Updates" => _updates.Value, "Services" => 312, _ => null },
        UrgentWhen = static name => name == "Updates",
        ItemLevel = static name => name == "Volumes" ? 1 : 0,
    };

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 300, Height = 420, Content = content }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows });
}
