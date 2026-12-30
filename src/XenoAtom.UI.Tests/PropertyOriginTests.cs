// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive.Inspection;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed partial class PropertyOriginTests
{
    [TestMethod]
    public void Origin_GoesUpToTheValuesThatSomebodyHasWritten()
    {
        var service = new Service { Memory = 12, Limit = 20 };
        var isFull = new Computed<bool>(() => service.Memory > service.Limit) { Name = "isFull" };
        var button = new Button("Free").IsEnabled(new Computed<bool>(() => isFull.Value));
        using var app = Create(button);
        var property = Get(app, button, "IsEnabled");
        Assert.IsTrue(property.IsBound);
        Assert.IsFalse(property.CanSet, "It follows a function.");
        Assert.IsTrue(property.CanOverride);
        var origin = property.Origin!;
        Assert.AreEqual(ValueOriginKind.Function, origin.Kind);
        Assert.AreEqual(app.Inspector.GetNode(button), origin.Target);
        var lines = origin.ToString().Split('\n');
        Assert.HasCount(5, lines);
        Assert.StartsWith($"Button.IsEnabled [{origin.Target}] = False", lines[0]);
        Assert.StartsWith("  function in PropertyOriginTests.cs:", lines[1]);
        Assert.StartsWith("    Computed<Boolean> \"isFull\", function in PropertyOriginTests.cs:", lines[2]);
        Assert.AreEqual("      Service.Memory = 12", lines[3]);
        Assert.AreEqual("      Service.Limit = 20", lines[4]);
        Assert.IsNull(Get(app, button, "Kind").Origin, "It has a value of its own.");
    }

    [TestMethod]
    public void APlaceOfAnotherBuild_IsNotTold()
    {
        var method = ((Func<double>)(() => 1)).Method;
        var (path, id) = (method.Module.Assembly.Location, method.Module.ModuleVersionId);
        Assert.StartsWith("PropertyOriginTests.cs:", FunctionPlace.Read(path, id, method.MetadataToken));

        // Somebody has built again while the app runs.
        Assert.IsNull(FunctionPlace.Read(path, Guid.NewGuid(), method.MetadataToken));
    }

    [TestMethod]
    public void AFunctionThatReadsNothing_IsTold()
    {
        // The analyzer of XenoAtom.Reactive finds the simple cases, and here it cannot look into the function.
        var field = 1.0;
        Func<double> function = GetWidth;
        var button = new Button("Go").Width(new Computed<double>(function));
        using var app = Create(button);
        var source = Get(app, button, "Width").Origin!.Sources.Single();
        Assert.IsTrue(source.ReadsNothing);
        Assert.Contains("(reads nothing that can change)", source.ToString());
        field = 2;
        app.Turn();
        Assert.AreEqual("50", Get(app, button, "Width").Value, "That is why it is told.");

        double GetWidth() => field * 50;
    }

    [TestMethod]
    public void AFunctionThatFails_IsTold()
    {
        var isOpen = new State<bool>(false);
        var visual = new Pair();
        visual.Bind.First.BindTo(new Computed<double>(() => isOpen.Value ? visual.Second : 1));
        visual.Bind.Second.BindTo(new Computed<double>(() => visual.First + 1));
        using var app = Create(visual);
        Assert.AreEqual("2", Get(app, visual, "Second").Value);

        // Now each one reads the other one, and the links of the last time are a circle.
        isOpen.Value = true;
        var first = Get(app, visual, "First");
        Assert.IsNull(first.Value);
        Assert.Contains("reads itself", first.Error!);
        Assert.IsNotEmpty(first.Origin!.ToString());
        Assert.AreEqual("NaN", Get(app, visual, "Width").Value, "The others are told as before.");
    }

    [TestMethod]
    public void Override_HoldsUntilTheReset()
    {
        var count = new State<double>(50);
        var button = new Button("Go").Width(new Computed<double>(() => count.Value));
        using var app = Create(button);
        var target = app.Inspector.GetNode(button);
        Assert.IsFalse(app.Inspector.ResetProperty(target, "Width"), "There is no override yet.");
        Assert.ThrowsExactly<InvalidOperationException>(() => app.Inspector.SetProperty(target, "Width", "80"));
        Assert.IsTrue(app.Inspector.OverrideProperty(target, "Width", "80"));
        Assert.IsTrue(app.Inspector.OverrideProperty(target, "Width", "90"));
        count.Value = 60;
        app.Turn();
        Assert.AreEqual(90, button.Size.Width);
        var property = Get(app, button, "Width");
        Assert.AreEqual((true, "90"), (property.IsOverridden, property.Value));
        Assert.Contains("function in PropertyOriginTests.cs", property.Origin!.ToString(), "What it followed before is told too.");
        Assert.IsTrue(app.Inspector.SetProperty(target, "Width", "95"), "Meanwhile it can be written.");
        Assert.AreEqual(95, button.Width);
        Assert.IsTrue(app.Inspector.ResetProperty(target, "Width"));
        app.Turn();
        Assert.AreEqual(60, button.Size.Width);
        Assert.IsFalse(Get(app, button, "Width").IsOverridden);
        Assert.IsFalse(app.Inspector.ResetProperty(target, "Width"));
    }

    [TestMethod]
    public void AResetThatFails_CanBeDoneLater()
    {
        var button = new Button("Go");
        var other = new Button("Other") { Width = 40 };
        button.Bind.Width.BindTo(other.Bind.Width);
        using var app = Create(new VStack(button, other));
        var target = app.Inspector.GetNode(button);
        app.Inspector.OverrideProperty(target, "Width", "80");
        other.Bind.Width.BindTo(button.Bind.Width);
        Assert.ThrowsExactly<InvalidOperationException>(() => app.Inspector.ResetProperty(target, "Width"), "Each would follow the other one.");
        Assert.IsTrue(Get(app, button, "Width").IsOverridden);
        other.Bind.Width.BindTo(new State<double>(50));
        Assert.IsTrue(app.Inspector.ResetProperty(target, "Width"));
        Assert.AreEqual(50, button.Width);
    }

    [TestMethod]
    public void Override_EndsWhenTheAppBindsAgain()
    {
        var button = new Button("Go") { Width = 40 };
        using var app = Create(button);
        var target = app.Inspector.GetNode(button);
        app.Inspector.OverrideProperty(target, "Width", "80");
        app.Inspector.ResetProperty(target, "Width");
        Assert.AreEqual(40, button.Width, "A value of its own comes back too.");
        app.Inspector.OverrideProperty(target, "Width", "80");
        var other = new State<double>(70);
        button.Bind.Width.BindTo(other);
        Assert.IsFalse(app.Inspector.ResetProperty(target, "Width"));
        Assert.AreEqual(70, button.Width);
        Assert.ThrowsExactly<FormatException>(() => app.Inspector.OverrideProperty(target, "Width", "wide"));
        Assert.ThrowsExactly<ArgumentException>(() => app.Inspector.OverrideProperty(target, "Colour", "1"));
        Assert.ThrowsExactly<InvalidOperationException>(() => app.Inspector.OverrideProperty(target, "IsPressed", "True"));
        app.Window.Content = null;
        Assert.IsFalse(app.Inspector.OverrideProperty(target, "Width", "1"));
        Assert.IsFalse(app.Inspector.ResetProperty(target, "Width"));
    }

    [TestMethod]
    public void Reads_TellWhatAVisualDependsOn()
    {
        var count = new State<int>(3) { Name = "count" };
        var text = new TextBlock(() => $"{count.Value}");
        var button = new Button("Go");
        using var app = Create(new VStack(text, button));
        var details = app.Inspector.GetDetails(app.Inspector.GetNode(text))!;
        var measure = details.Reads.Single(static run => run.Run == RunKind.Measure);
        Assert.IsTrue(measure.Reads.Any(static read => read is { Name: "State<Int32> \"count\"", Value: "3" }));
        Assert.IsFalse(measure.Reads.Any(static read => read.Name.EndsWith(".Width", StringComparison.Ordinal)), "Each visual reads its width.");
        Assert.AreEqual(app.Inspector.GetNode(app.Window), details.Group);
        var record = details.Reads.Single(static run => run.Run == RunKind.Record);
        Assert.IsTrue(record.Reads.Any(read => read.Name == "Button.IsHovered" && read.Target == app.Inspector.GetNode(button)), "The group is recorded together.");
    }

    [TestMethod]
    public void AnOverrideAndItsReset_AreInTheLog()
    {
        var width = new State<double>(50);
        var button = new Button("Go").Width(new Computed<double>(() => width.Value));
        using var app = Create(button);
        using var listening = app.Inspector.Changes.Listen();
        var target = app.Inspector.GetNode(button);
        app.Inspector.OverrideProperty(target, "Width", "80");
        app.Turn();
        app.Inspector.ResetProperty(target, "Width");
        app.Turn();
        var log = app.Inspector.Changes.ToString();
        Assert.Contains("OverrideProperty Width on Button", log);
        Assert.Contains($"Button [{target}].Width: 50 → 80", log);
        Assert.Contains("ResetProperty Width on Button", log);
        Assert.Contains($"Button [{target}].Width: 80 → 50", log);
    }

    private static PropertyDetails Get(TestApplication app, Visual visual, string name)
        => app.Inspector.GetDetails(app.Inspector.GetNode(visual))!.Properties.Single(property => property.Name == name);

    private static TestApplication Create(Visual content) => new(() => new Window("Test") { Width = 400, Height = 200, Content = content });

    private sealed partial class Pair : Visual
    {
        [Bindable]
        public partial double First { get; set; }

        [Bindable]
        public partial double Second { get; set; }
    }

    private sealed partial class Service
    {
        [Bindable]
        public partial double Memory { get; set; }

        [Bindable]
        public partial double Limit { get; set; }
    }
}
