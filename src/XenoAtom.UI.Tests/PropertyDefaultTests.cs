// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the details of a property tell besides its value: its default, and why a command is off.</summary>
[TestClass]
public sealed partial class PropertyDefaultTests
{
    [TestMethod]
    public void Default_IsTheValueOfTheDeclaration()
    {
        using var app = new TestApplication(static () => new Window("Mixer") { Content = new Slider { Minimum = -60, Maximum = 12, Id = "gain" } });
        var details = Get(app, "gain");
        Assert.AreEqual(("0", false), Tell(details, nameof(Slider.Minimum)));
        Assert.AreEqual(("1", false), Tell(details, nameof(Slider.Maximum)));
        Assert.AreEqual(("NaN", true), Tell(details, nameof(Slider.DefaultValue)));
        Assert.AreEqual(("NaN", true), Tell(details, nameof(Visual.Width)));
        Assert.AreEqual((null, true), Tell(details, nameof(Visual.Name)));

        // The ends of the range are with the node.
        Assert.AreEqual((-60d, 12d), (details.Node.Range!.Value.Minimum, details.Node.Range.Value.Maximum));
    }

    [TestMethod]
    public void VisualThatNobodyHasChanged_HasOnlyDefaults()
    {
        using var app = new TestApplication(static () => new Window("Mixer") { Content = new Made() });
        var properties = app.Inspector.GetDetails(app.Find<Made>().Target)!.Properties;
        var changed = properties.Where(static property => property is { CanSet: true, IsDefault: false }).Select(static property => $"{property.Name} = {property.Value}, and not {property.Default}");
        Assert.AreEqual("", string.Join("\n", changed));
    }

    [TestMethod]
    public void WindowsAndScrollViewers_BeginWithTheirDefaults()
    {
        using var app = new TestApplication(static () => new Window("Mixer") { Content = new ScrollViewer(new Made()) { Id = "scroll" } });
        Assert.AreEqual((nameof(ScrollDirections.Vertical), true), Tell(Get(app, "scroll"), nameof(ScrollViewer.Directions)));
        Assert.AreEqual((ThemeColor.Plate.ToString(), true), Tell(app.Inspector.GetDetails(app.Inspector.GetNode(app.Window))!, nameof(Window.Background)));
    }

    [TestMethod]
    public void PlateThatNobodyHasChanged_HasItsDefaultPadding()
    {
        using var app = new TestApplication(static () => new Window("Mixer") { Content = new Plate(new Slider()) { Id = "plate" } });
        Assert.AreNotEqual(false, Tell(Get(app, "plate"), nameof(Plate.Padding)).Item2);
    }

    [TestMethod]
    public void Default_FollowsAChange()
    {
        using var app = new TestApplication(static () => new Window("Mixer") { Content = new Button("Save") { Id = "save" } });
        var target = Get(app, "save").Node.Target;
        app.Run(() => app.Inspector.SetProperty(target, nameof(Button.Kind), "Primary"));
        Assert.AreEqual((nameof(ButtonKind.Normal), false), Tell(Get(app, "save"), nameof(Button.Kind)));
        app.Run(() => app.Inspector.SetProperty(target, nameof(Button.Kind), "Normal"));
        Assert.AreEqual((nameof(ButtonKind.Normal), true), Tell(Get(app, "save"), nameof(Button.Kind)));
    }

    [TestMethod]
    public void Default_ThatIsMadeByCode_IsNotKnown()
    {
        using var app = new TestApplication(static () => new Window("Mixer") { Content = new Made { Id = "made" } });
        Assert.AreEqual((null, null), Tell(Get(app, "made"), nameof(Made.Root)));
    }

    [TestMethod]
    public void Default_NeverTellsASecret()
    {
        using var app = new TestApplication(static () => new Window("Mixer") { Content = new Made { Id = "made" } });
        var target = Get(app, "made").Node.Target;
        foreach (var name in new[] { nameof(Made.Caption), nameof(Made.Hint), nameof(Made.Code) })
        {
            // Code of the app answers, and nobody knows from where. Its value can have come from a secret.
            Assert.AreEqual((null, null), Tell(Get(app, "made"), name), name);
        }

        Assert.AreEqual(("", true), Tell(Get(app, "made"), nameof(Made.Title)));
        Assert.AreEqual((ThemeColor.Accent.ToString(), true), Tell(Get(app, "made"), nameof(Made.Color)));
    }

    [TestMethod]
    public void Default_ThatIsTheTextOfASecret_IsNotTold()
    {
        var password = new State<string?>("hunter2");
        using var app = new TestApplication(() => new Window("Mixer") { Content = new VStack(new Locked(password), new Made { Id = "made", Password = "" }) });
        Assert.AreEqual((null, null), Tell(Get(app, "made"), nameof(Made.Password)));
    }

    [TestMethod]
    public void ButtonOfACommand_TellsWhyItIsOff()
    {
        var canSave = new State<bool>(false);
        var end = new TaskCompletionSource();
        var save = new Command("Save", () => end.Task) { CanExecute = () => canSave.Value };
        using var app = new TestApplication(() => new Window("Files") { Content = new Button(save) { Id = "save" } });
        var why = GetWhy();
        Assert.Contains("Command.IsRunning = False", why);
        Assert.Contains("State<Boolean> = False", why);

        app.Run(() => canSave.Value = true);
        Assert.Contains("State<Boolean> = True", GetWhy());

        app.Find<Button>().Click();
        Assert.Contains("Command.IsRunning = True", GetWhy());
        end.SetResult();
        app.WaitUntil(() => !save.IsRunning);
        Assert.Contains("Command.IsRunning = False", GetWhy());

        string GetWhy() => Get(app, "save").Properties.Single(static property => property.Name == nameof(Visual.IsEnabled)).Origin!.ToString();
    }

    private static VisualDetails Get(TestApplication app, string id) => app.Inspector.GetDetails(app.Find(id).Target)!;

    private static (string? Default, bool? IsDefault) Tell(VisualDetails details, string name)
    {
        var property = details.Properties.Single(property => property.Name == name);
        return (property.Default, property.IsDefault);
    }

    private sealed partial class Made : Visual
    {
        [Bindable]
        public partial double Root { get; set; } = Math.Sqrt(2);

        [Bindable]
        public partial string? Caption { get; set; } = Settings.Caption;

        [Bindable]
        public partial string? Hint { get; set; } = Settings.Hint;

        [Bindable]
        public partial int Code { get; set; } = Settings.Code;

        [Bindable]
        public partial string? Title { get; set; } = string.Empty;

        [Bindable]
        public partial ThemeColor Color { get; set; } = ThemeColor.Accent;

        [Bindable]
        public partial string? Password { get; set; } = "hunter2";
    }

    private static class Settings
    {
        public static readonly string Hint = "hunter2";

        public static string Caption => Hint;

        public static int Code => 739281;
    }

    private sealed class Locked(State<string?> password) : Visual
    {
        protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.IsSecret, semantics.Value) = (Role.TextBox, true, password.Value);
    }
}
