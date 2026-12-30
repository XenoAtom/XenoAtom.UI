// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace XenoAtom.UI.Generators.Tests;

[TestClass]
public sealed class RoutedEventGeneratorTests
{
    private const string Dial = """
        public sealed class TurnedEventArgs(double angle) : XenoAtom.UI.Input.RoutedEventArgs { public double Angle { get; } = angle; }

        public partial class Dial : Visual
        {
            /// <summary>Called when the user has turned it.</summary>
            [XenoAtom.UI.Input.RoutedEvent] public partial event EventHandler<TurnedEventArgs>? Turned;

            public void Turn(double angle) { if (HasListener(TurnedEvent)) { Raise(TurnedEvent, new TurnedEventArgs(angle)); } }
        }
        """;

    [TestMethod]
    public void Event_HasAMethodThatGivesBackTheTypeOfTheCaller()
    {
        var project = new TestProject(Dial + """

            public sealed partial class Knob : Dial;

            public static class Program
            {
                public static string Run()
                {
                    var text = "";
                    Knob knob = new Knob().OnTurned(e => text += $"{e.Angle} ").Width(10);
                    var panel = new VStack(knob);
                    panel.AddHandler(Dial.TurnedEvent, (sender, e) => text += $"{sender!.GetType().Name} {e.Source!.GetType().Name} ");
                    knob.Turned += (_, e) => e.IsHandled = true;
                    knob.Turn(1);
                    return text + Dial.TurnedEvent + " " + Dial.TurnedEvent.Strategy;
                }
            }
            """);
        Assert.AreEqual("1 Turned Bubble", project.Run());
    }

    [TestMethod]
    public void GenericNestedAndHiddenClasses_HaveEvents()
    {
        var project = new TestProject("""
            public sealed class ChosenEventArgs<T>(T value) : XenoAtom.UI.Input.RoutedEventArgs { public T Value { get; } = value; }

            public static partial class Outer<TKey> where TKey : notnull
            {
                public partial class Choice<T> : Visual where T : class, IComparable<T>
                {
                    [XenoAtom.UI.Input.RoutedEvent(XenoAtom.UI.Input.RoutingStrategy.Direct)] public partial event EventHandler<ChosenEventArgs<(TKey, T?)>>? Chosen;
                    [XenoAtom.UI.Input.RoutedEvent(XenoAtom.UI.Input.RoutingStrategy.Tunnel)] internal partial event EventHandler<XenoAtom.UI.Input.RoutedEventArgs>? @event;
                    [XenoAtom.UI.Input.RoutedEvent] private partial event EventHandler<XenoAtom.UI.Input.RoutedEventArgs>? Hidden;
                    public void Choose(TKey key, T? value) { Hidden += (_, _) => { }; Raise(HiddenEvent); Raise(eventEvent); Raise(ChosenEvent, new((key, value))); }
                }
            }

            public static class Program
            {
                public static string Run()
                {
                    var text = "";
                    var choice = new Outer<int>.Choice<string>().OnChosen(e => text += $"{e.Value} ").Onevent(_ => text += "event ");
                    choice.Choose(3, "a");
                    return text;
                }
            }
            """);
        Assert.AreEqual("event (3, a) ", project.Run());
    }

    [TestMethod]
    public void EventOfALibrary_IsUsedByAnApp()
    {
        var library = new TestProject(Dial).ToLibrary();
        var app = new TestProject("""
            public static class Program
            {
                public static void Run() => new VStack(new Dial().OnTurned(e => Console.Write(e.Angle))).OnTurned();
                private static void OnTurned(this VStack stack) => stack.AddHandler(Dial.TurnedEvent, (_, _) => { });
            }
            """, library);
        Assert.AreEqual("", string.Join("\n", app.GetProblems()));
    }

    [TestMethod]
    public void OtherClass_KeepsItsFile()
    {
        var project = new TestProject(Dial);
        var other = project.Compilation.AddSyntaxTrees(TestProject.Parse("public sealed partial class Other : Visual { [XenoAtom.UI.Input.RoutedEvent] public partial event EventHandler<XenoAtom.UI.Input.RoutedEventArgs>? Done; }"));
        var result = project.Driver.RunGenerators(other).GetRunResult().Results.Single(static result => result.Generator.GetGeneratorType() == typeof(RoutedEventGenerator));
        var reasons = result.TrackedSteps[RoutedEventGenerator.TypesStep].SelectMany(static step => step.Outputs).Select(static output => output.Reason);
        CollectionAssert.AreEquivalent((IncrementalStepRunReason[])[IncrementalStepRunReason.Unchanged, IncrementalStepRunReason.New], reasons.ToArray());
    }
}
