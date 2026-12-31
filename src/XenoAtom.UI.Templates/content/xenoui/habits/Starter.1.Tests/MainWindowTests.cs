using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace Starter._1.Tests;

/// <summary>Uses the window as a person does. It needs no display.</summary>
[TestClass]
public sealed class MainWindowTests
{
    // A Friday. The clock and the culture of a test are never those of the computer.
    private static readonly TestOptions s_options = new() { Start = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero) };

    [TestMethod]
    public void Click_OnToday_CountsTheHabit()
    {
        using var app = Open();
        Assert.IsTrue(app.Exists(Role.Text, "3 of 8 done today"));

        app.Find(Role.CheckBox, "Read 20 pages, Friday").Click();

        Assert.IsTrue(app.Exists(Role.Text, "4 of 8 done today"));
    }

    [TestMethod]
    public void NewHabit_IsInTheList()
    {
        using var app = Open();
        app.PressKey(Key.N, KeyModifiers.Control);
        app.Type("Call a friend");
        app.PressKey(Key.Enter);

        Assert.IsFalse(app.Exists(Role.Dialog));
        Assert.IsTrue(app.Exists(Role.Button, "More for Call a friend"));
    }

    [TestMethod]
    public void NewHabit_NeedsAName()
    {
        using var app = Open();
        app.PressKey(Key.N, KeyModifiers.Control);
        Assert.IsNull(app.Find(Role.TextBox, "Name").Error);

        app.Find(Role.Button, "Add").Click();

        Assert.AreEqual("This is required.", app.Find(Role.TextBox, "Name").Error);
    }

    [TestMethod]
    public void NewHabit_NeedsAGoalOfOneWeek()
    {
        using var app = Open();
        app.PressKey(Key.N, KeyModifiers.Control);
        app.Type("Call a friend");
        app.Find(Role.RadioButton, "Rest").Click();
        app.Find(Role.NumberBox, "Days a week").Fill("29");
        app.Find(Role.Button, "Add").Click();
        Assert.IsTrue(app.Exists(Role.Dialog));

        app.Find(Role.NumberBox, "Days a week").Fill("2");
        app.Find(Role.Button, "Add").Click();
        Assert.IsFalse(app.Exists(Role.Dialog));
    }

    [TestMethod]
    public void Midnight_BeginsANewDay()
    {
        using var app = Open();
        app.Advance(TimeSpan.FromHours(12));
        Assert.IsTrue(app.Exists(Role.Text, "0 of 8 done today"));
    }

    [TestMethod]
    public void Remove_CanBeUndone()
    {
        using var app = Open();
        app.Find(Role.Button, "More for Draw something").Click();
        app.Find(Role.MenuItem, "Remove").Click();
        Assert.IsFalse(app.Exists(Role.Button, "More for Draw something"));

        app.Find(Role.Button, "Undo").Click();
        Assert.IsTrue(app.Exists(Role.Button, "More for Draw something"));
    }

    [TestMethod]
    public void RandomUse_FindsNoFault() => TestApplication.Explore(MainWindow.Create, seed: 1, actions: 300, s_options);

    private static TestApplication Open() => new(MainWindow.Create, s_options);
}
