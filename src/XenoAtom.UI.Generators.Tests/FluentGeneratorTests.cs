// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace XenoAtom.UI.Generators.Tests;

[TestClass]
public sealed class FluentGeneratorTests
{
    private const string Dial = """
        public sealed partial class Dial : Visual
        {
            [Bindable] public partial double Gain { get; set; }
            [Bindable] public partial string? Label { get; set; }
        }
        """;

    [TestMethod]
    public void Methods_TakeAValueAndWhatCanBeFollowed()
    {
        var project = new TestProject(Dial + """

            public static class Program
            {
                public static string Run()
                {
                    var state = new State<double>(2);
                    var constant = new Dial().Gain(1).Label("a");
                    var follows = new Dial().Gain(state).Label(() => $"{state.Value}");
                    var computed = new Dial().Gain(new Computed<double>(() => state.Value * 10));
                    var bound = new Dial().Gain(follows.Bind.Gain);
                    state.Value = 3;
                    return $"{constant.Gain} {constant.Label} {follows.Gain} {follows.Label} {computed.Gain} {bound.Gain}";
                }
            }
            """);
        Assert.AreEqual("1 a 3 3 30 3", project.Run());
    }

    [TestMethod]
    public void MethodsForAColorOfTheTheme_TakeAPlainColorToo()
    {
        var project = new TestProject("""
            public sealed partial class Lamp : Visual
            {
                [Bindable] public partial ThemeColor Light { get; set; }
                [Bindable] public partial ThemeColor? Glow { get; set; }
            }

            public static class Program
            {
                public static string Run()
                {
                    var red = XenoAtom.Drawing.Color.FromSrgb(255, 0, 0);
                    var state = new State<ThemeColor>(ThemeColor.Ink);
                    var plain = new Lamp().Light(red).Glow(red);
                    var role = new Lamp().Light(ThemeColor.Accent).Glow(ThemeColor.Signal);
                    var follows = new Lamp().Light(state).Glow(() => state.Value);
                    var none = new Lamp().Glow(red).Glow((ThemeColor?)null);
                    return $"{plain.Light == red} {plain.Glow == red} {role.Light} {role.Glow} {follows.Light} {follows.Glow} {none.Glow is null}";
                }
            }
            """);
        Assert.AreEqual("True True Accent Signal Ink Ink True", project.Run());
    }

    [TestMethod]
    public void Methods_GiveBackTheTypeOfTheCaller()
    {
        // The control comes from another assembly, and its base class has methods too.
        var project = new TestProject("""
            public abstract partial class Knob : Visual { [Bindable] public partial int Steps { get; set; } }
            public sealed partial class Dial : Knob { [Bindable] public partial int Gain { get; set; } }

            public static class Program
            {
                public static string Run()
                {
                    Dial dial = new Dial().Steps(2).Width(10).Gain(3).IsEnabled(false);
                    Button button = new Button("Go").Margin(4).Kind(ButtonKind.Quiet).Width(20);
                    return $"{dial.Steps} {dial.Width} {dial.Gain} {dial.IsEnabled} {button.Kind} {button.Width}";
                }
            }
            """);
        Assert.AreEqual("2 10 3 False Quiet 20", project.Run());
    }

    [TestMethod]
    public void GenericAndNestedClasses_HaveMethods()
    {
        var project = new TestProject("""
            namespace Some.Place
            {
                public partial class Choice<T, @class> : Visual
                    where T : class?, IComparable<T>?
                    where @class : struct, Enum
                {
                    [Bindable] public partial T? Value { get; set; }
                    [Bindable] public partial @class @event { get; set; }
                }

                public static partial class Outer
                {
                    internal sealed partial class Inner : Visual { [Bindable] public partial int Count { get; set; } }
                }

                public sealed partial class List<T> : Visual where T : notnull, new() { [Bindable] public partial T Item { get; set; } = new(); }
                public sealed partial class List : Visual { [Bindable] public partial int Count { get; set; } }
                public sealed partial class Numbers<T> : Visual where T : unmanaged { [Bindable] internal partial T Item { get; set; } }
            }

            public static class Program
            {
                public static string Run()
                {
                    var choice = new Some.Place.Choice<string, DayOfWeek>();
                    Some.Place.Choice<string, DayOfWeek> same = Some.Place.ChoiceOfTOfclassFluent.@event(Some.Place.ChoiceOfTOfclassFluent.Value(choice, "x"), DayOfWeek.Friday);
                    var inner = Some.Place.Outer_InnerFluent.Count(new Some.Place.Outer.Inner(), 5);
                    var list = Some.Place.ListOfTFluent.Item(new Some.Place.List<int>(), () => 6);
                    var numbers = Some.Place.NumbersOfTFluent.Item(new Some.Place.Numbers<byte>(), (byte)7);
                    return $"{same.Value} {same.@event} {inner.Count} {list.Item} {numbers.Item} {Some.Place.ListFluent.Count(new Some.Place.List(), 8).Count}";
                }
            }
            """);
        Assert.AreEqual("x Friday 5 6 7 8", project.Run());
    }

    [TestMethod]
    [DataRow("public sealed partial class A : Visual { [Bindable] public partial int P { get; private set; } }", DisplayName = "Private setter")]
    [DataRow("public sealed partial class A : Visual { [Bindable] public partial int P { get; internal set; } }", DisplayName = "Internal setter")]
    [DataRow("public partial class A : Visual { [Bindable] protected partial int P { get; set; } }", DisplayName = "Protected property")]
    [DataRow("public sealed partial class A : Visual { [Bindable] public partial int P { get; init; } }", DisplayName = "Init")]
    [DataRow("public sealed partial class A : Visual { [Bindable] public partial Action? P { get; set; } }", DisplayName = "Delegate")]
    [DataRow("public sealed partial class A { [Bindable] public partial int P { get; set; } }", DisplayName = "Not a visual")]
    [DataRow("public partial class O { private sealed partial class A : Visual { [Bindable] public partial int P { get; set; } } }", DisplayName = "Private class")]
    public void PropertyThatOthersCannotSet_HasNoMethods(string source)
    {
        var project = new TestProject(source);
        Assert.IsEmpty(project.Generated);
        Assert.AreEqual("", string.Join("\n", project.GetProblems()));
    }

    [TestMethod]
    public void Override_UsesTheMethodsOfTheBase()
    {
        var project = new TestProject("""
            public partial class Knob : Visual { [Bindable] public virtual partial int Steps { get; set; } }
            public sealed partial class Dial : Knob { [Bindable] public override partial int Steps { get; set; } }

            public static class Program
            {
                public static string Run()
                {
                    var state = new State<int>(1);
                    Dial dial = new Dial().Steps(state);
                    state.Value = 2;
                    return $"{dial.Steps}";
                }
            }
            """);
        Assert.HasCount(1, project.Generated);
        Assert.AreEqual("2", project.Run());
    }

    [TestMethod]
    public void NamesThatDifferOnlyInTheCase_HaveTheirOwnFiles()
    {
        var project = new TestProject("""
            public sealed partial class Dial : Visual { [Bindable] public partial int A { get; set; } }
            public sealed partial class DIAL : Visual { [Bindable] public partial int B { get; set; } }
            public static class Program { public static string Run() => $"{new Dial().A(1).A} {new DIAL().B(2).B}"; }
            """);
        Assert.HasCount(2, project.Generated);
        Assert.AreEqual("1 2", project.Run());
    }

    [TestMethod]
    [DataRow("public sealed class Other { public int Number => 1; }", DisplayName = "Another class")]
    [DataRow("public sealed partial class Other : Visual { [Bindable] public partial int Number { get; set; } }", DisplayName = "Another visual")]
    public void ChangeSomewhereElse_WritesNothingAgain(string change)
    {
        var project = new TestProject(Dial);
        var driver = project.Driver.RunGenerators(project.Compilation.AddSyntaxTrees(TestProject.Parse(change).WithFilePath("Other.cs")));
        var types = TestProject.GetResult(driver).TrackedSteps[FluentGenerator.TypesStep];
        var dial = types.SelectMany(static step => step.Outputs).Single(static output => output.Value.ToString()!.Contains("Dial", StringComparison.Ordinal));
        Assert.IsTrue(dial.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged, $"{dial.Reason}");
    }
}
