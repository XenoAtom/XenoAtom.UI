// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The code of <c>doc/values.md</c>. It compiles, and does what the page says.</summary>
[TestClass]
public sealed class ValuesPageTests
{
    [TestMethod]
    public void ManyValues()
    {
        var (memory, restarts, level) = (new State<int>(80), new State<bool>(true), new State<string>("Info"));

        var limits = new PropertyGrid(
            new NumberProperty<int>("Memory", memory) { Group = "Limits", Unit = "MiB", Default = 64 },
            new SwitchProperty("Restart", restarts) { Group = "Start", Default = true },
            new ChoiceProperty<string>("Log level", level, "Error", "Info", "Debug") { Group = "Start" });

        using var app = TestApplication.Show(limits);
        app.Find(Role.Button, "Reset Memory").Click();
        Assert.AreEqual(64, memory.Value);
    }

    [TestMethod]
    public void ValuesOfAControl()
    {
        var button = new Button("Save");
        var grid = new PropertyGrid(PropertyList.Of(button)) { ShowsSearch = true };

        using var app = TestApplication.Show(grid);
        app.Find(Role.SearchBox).Fill("IsEnabled");
        app.Find(Role.Switch, "IsEnabled").Click();
        Assert.IsFalse(button.IsEnabled);
    }

    [TestMethod]
    public void AValueOfAnotherProcess()
    {
        var values = new State<Dictionary<string, string?>>(new() { ["Width"] = "120" });

        var width = new RemoteProperty("Width", () => values.Value["Width"], text => WriteAsync("Width", text)) { Default = "100" };

        using var app = TestApplication.Show(new PropertyGrid(width));
        app.Find(Role.Button, "Reset Width").Click();
        app.Turn();
        Assert.AreEqual("100", app.Find(Role.TextBox, "Width").Value);

        Task<string?> WriteAsync(string name, string? text)
        {
            values.Value = new(values.Value) { [name] = text };
            return Task.FromResult<string?>(null);
        }
    }

    [TestMethod]
    public void Settings()
    {
        var keepsLog = new State<bool>(false);
        var isShared = new State<bool>(true);
        var isFollowing = new State<bool>(true);

        var settings = new VStack(
            new CheckBox("Keep a full log").IsOn(keepsLog),
            new Switch("Share with this network", "Others see this computer").IsOn(isShared).HorizontalAlignment(HorizontalAlignment.Stretch),
            new ToggleButton("Follow").IsOn(isFollowing));

        using var app = TestApplication.Show(settings);
        app.Find(Role.CheckBox, "Keep a full log").Click();
        app.Find(Role.Switch, "Share with this network").Click();
        Assert.IsTrue(keepsLog.Value);
        Assert.IsFalse(isShared.Value);
    }

    [TestMethod]
    public void AllServices()
    {
        State<bool>[] services = [new(true), new(false), new(false)];
        var all = new CheckBox("All services")
            .IsOn(() => services.All(static service => service.Value))
            .IsMixed(() => services.Any(static service => service.Value) && !services.All(static service => service.Value));
        all.Toggled += (_, _) =>
        {
            var isOn = !services.All(static service => service.Value);
            foreach (var service in services)
            {
                service.Value = isOn;
            }
        };

        using var app = TestApplication.Show(all);
        var box = app.Find(Role.CheckBox, "All services");
        Assert.AreEqual(SemanticToggle.Mixed, box.Node.Toggle);
        box.Click();
        Assert.AreEqual(SemanticToggle.On, box.Node.Toggle);
        box.Click();
        Assert.AreEqual(SemanticToggle.Off, box.Node.Toggle);
    }

    private enum Update
    {
        AtNight,
        Ask,
        Never,
    }

    [TestMethod]
    public void Updates()
    {
        var update = new State<Update>(Update.Ask);

        var updates = new RadioGroup<Update>(update,
            new RadioButton<Update>(Update.AtNight, "Install at night", "When nobody uses the computer"),
            new RadioButton<Update>(Update.Ask, "Ask me", "A message, never in the middle of work"),
            new RadioButton<Update>(Update.Never, "Never")) { Spacing = 8, Name = "Updates" };

        using var app = TestApplication.Show(updates);
        app.PressKey(Input.Key.Tab);
        app.PressKey(Input.Key.Down);
        Assert.AreEqual(Update.Never, update.Value);
    }

    private enum View
    {
        List,
        Grid,
        Details,
    }

    [TestMethod]
    public void Views()
    {
        var view = new State<View>(View.List);

        var views = new SegmentedControl<View>(view, View.List, View.Grid, View.Details);
        var icons = new SegmentedControl<View>(view, static view => new Icon(view switch
        {
            View.List => Icons.List,
            View.Grid => Icons.Grid,
            _ => Icons.Sidebar,
        }).Name($"{view}"), View.List, View.Grid, View.Details);

        var hasDetails = new State<bool>(false);
        views.Segments[2].IsEnabled(() => hasDetails.Value);
        using var app = TestApplication.Show(new VStack(views.Name("Text"), icons.Name("Icons")));
        app.Find(Role.RadioGroup, "Icons").Find(Role.RadioButton, "Grid").Click();
        Assert.AreEqual(View.Grid, view.Value);
        Assert.IsTrue(app.Find(Role.RadioGroup, "Text").Find(Role.RadioButton, "Grid").IsSelected);
        app.Window.FocusedVisual!.Focus();
        app.PressKey(Input.Key.Right);
        Assert.AreEqual(View.Details, view.Value);
    }

    [TestMethod]
    public void OutputOfADevice()
    {
        var device = new State<(string Output, double Volume)>(("Speakers", .5));

        var output = new Select<string>(new Computed<string>(() => device.Value.Output), "Speakers", "Headphones");
        output.Chosen += (_, e) => device.Value = device.Value with { Output = e.Value };

        using var app = TestApplication.Show(output);
        app.Find(Role.ComboBox).Expand();
        app.Find(Role.ListItem, "Headphones").Click();
        Assert.AreEqual(("Headphones", .5), device.Value);
        Assert.AreEqual("Headphones", app.Find(Role.ComboBox).Value);
    }

    [TestMethod]
    public void Rates()
    {
        var (file, names) = (new State<string>(""), new BindableList<string> { "a.txt" });
        var rate = new State<int>(48000);

        var rates = new Select<int>(rate, static rate => $"{rate / 1000.0} kHz", 44100, 48000, 96000, 192000) { Name = "Sample rate" };
        var files = new Select<string>(file) { Choices = names, Placeholder = "No file" };

        using var app = TestApplication.Show(new VStack(rates, files.Name("File")));
        Assert.AreEqual("48 kHz", app.Find(Role.ComboBox, "Sample rate").Value);
        app.Find(Role.ComboBox, "Sample rate").Expand();
        app.Find(Role.ListItem, "44.1 kHz").Click();
        Assert.AreEqual(44100, rate.Value);
        app.Run(() => names.Add("b.txt"));
        app.Find(Role.ComboBox, "File").Expand();
        app.Find(Role.ListItem, "b.txt").Select();
        Assert.AreEqual("b.txt", file.Value);
    }

    [TestMethod]
    public void ManyChoices()
    {
        Country[] countries = [new("Andorra"), new("Belgium"), new("Côte d’Ivoire"), new("Norway")];
        var host = new State<string>("");

        var country = new State<Country>(countries[0]);

        var countryBox = new ComboBox<Country>(country, static c => c.Name) { Choices = countries, Name = "Country" };
        var hostBox = new ComboBox(host, "studio.local", "stage.local") { Name = "Host" };

        using var app = TestApplication.Show(new VStack(countryBox, hostBox));
        countryBox.Focus();
        countryBox.SelectAll();
        app.Turn();
        app.Type("cot");
        app.PressKey(Input.Key.Enter);
        Assert.AreEqual(countries[2], country.Value);
        hostBox.Focus();
        app.Turn();
        app.Type("st");
        app.PressKey(Input.Key.Down);
        app.PressKey(Input.Key.Enter);
        Assert.AreEqual("studio.local", host.Value);
    }

    [TestMethod]
    public void Gain()
    {
        var saved = new List<double>();
        void Save(double value) => saved.Add(value);

        var gain = new State<double>(-6);

        var fader = new Slider(gain)
        {
            Name = "Gain",
            Minimum = -60,
            Maximum = 12,
            Step = .5,
            DefaultValue = 0,
            Format = static value => $"{value:0.0} dB",
        };
        fader.ValueCommitted += (_, _) => Save(gain.Value);

        using var app = TestApplication.Show(fader);
        app.PressKey(Input.Key.Tab);
        app.PressKey(Input.Key.Up);
        app.PressKey(Input.Key.PageUp);
        CollectionAssert.AreEqual(new[] { -5.5, -.5 }, saved);
    }

    [TestMethod]
    public void Memory()
    {
        var memory = new State<int>(512);

        var box = new NumberBox<int>(memory) { Name = "Memory", Unit = "MiB", Minimum = 64, Maximum = 65536, Step = 64 };

        using var app = TestApplication.Show(box);
        app.PressKey(Input.Key.Tab);
        app.PressKey(Input.Key.Up);
        Assert.AreEqual(576, memory.Value);
        app.Type("1024/3");
        Assert.AreEqual(341, memory.Value);
    }

    [TestMethod]
    public void Page_HasThisCode()
    {
        var code = Squeeze(File.ReadAllText(GetPath()));
        var page = File.ReadAllText(Path.Combine(Path.GetDirectoryName(GetPath())!, "..", "..", "doc", "values.md"));
        var samples = page.Split("```csharp").Skip(1).Select(static part => part[..part.IndexOf("```", StringComparison.Ordinal)]).ToArray();
        Assert.IsNotEmpty(samples);
        foreach (var sample in samples)
        {
            Assert.Contains(Squeeze(sample), code, StringComparison.Ordinal, sample);
        }

        static string Squeeze(string text) => string.Concat(text.Where(static character => !char.IsWhiteSpace(character)));

        static string GetPath([CallerFilePath] string path = "") => path;
    }

    private sealed record Country(string Name);
}
