// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace XenoAtom.UI.Generators.Tests;

/// <summary>The project of each test is another assembly than the framework, and does not see its internals: as an app or a library.</summary>
[TestClass]
public sealed class VisitPropertiesGeneratorTests
{
    // Writes each property as "name:type=value", with a "!" behind what cannot be set and a "?" behind what cannot be parsed.
    private const string Reader = """

        public sealed class Reader : XenoAtom.UI.Inspection.PropertyVisitor
        {
            private readonly System.Text.StringBuilder _text = new();
            private bool _isOwn;
            public override void Visit<T>(Binding<T> property, XenoAtom.UI.Inspection.PropertyText<T> text)
            {
                // The properties of Visual are the same in each test.
                if (_isOwn) _text.Append($"{property.Accessor.Name}:{text.TypeName}={text.Format(property.Peek()) ?? "null"}{(property.IsReadOnly ? "!" : "")}{(text.CanParse ? "" : "?")} ");
                _isOwn |= property.Accessor.Name == "Position";
            }
            public override string ToString() => _text.ToString().TrimEnd();
        }
        public interface IReadable { void Read(XenoAtom.UI.Inspection.PropertyVisitor visitor); }
        """;

    [TestMethod]
    public void Properties_AreShownWithTheirTypes()
    {
        Assert.AreEqual(
            "Gain:double=1.5 Label:string?=null Title:string= Day:DayOfWeek=Friday Maybe:int?=null Ink:ThemeColor=Accent Letter:char=x Link:Uri?=null? Items:List<string>?=null? Run:Action?=null?",
            Read("""
                public sealed partial class Dial : Visual, IReadable
                {
                    [Bindable] public partial double Gain { get; set; } = 1.5;
                    [Bindable] public partial string? Label { get; set; }
                    [Bindable] public partial string Title { get; set; } = "";
                    [Bindable] public partial DayOfWeek Day { get; set; } = DayOfWeek.Friday;
                    [Bindable] public partial int? Maybe { get; set; }
                    [Bindable] public partial ThemeColor Ink { get; set; } = ThemeColor.Accent;
                    [Bindable] public partial char Letter { get; set; } = 'x';
                    [Bindable] public partial Uri? Link { get; set; }
                    [Bindable] public partial System.Collections.Generic.List<string>? Items { get; set; }
                    [Bindable] public partial Action? Run { get; set; }
                    public void Read(XenoAtom.UI.Inspection.PropertyVisitor visitor) => VisitProperties(visitor);
                }
                """));
    }

    [TestMethod]
    public void GenericEnum_CanBeSet()
    {
        Assert.AreEqual(
            "Choice:DayOfWeek=Sunday",
            Read("""
                public partial class Choice<T> : Visual where T : struct, Enum
                {
                    [Bindable] public partial T Choice { get; set; }
                }
                public sealed class Dial : Choice<DayOfWeek>, IReadable
                {
                    public void Read(XenoAtom.UI.Inspection.PropertyVisitor visitor) => VisitProperties(visitor);
                }
                """.Replace("Choice<", "Chooser<")));
    }

    [TestMethod]
    [DataRow("System.IParsable<T>", "NullableParsable")]
    [DataRow("System.Numerics.INumberBase<T>", "NullableNumber")]
    public void ATypeParameterForAClassOrAValue_CanBeNull(string constraint, string text)
    {
        var project = new TestProject($$"""
            public partial class Box<T> : Visual where T : {{constraint}}
            {
                [Bindable] public partial T? Value { get; set; }
            }
            """);
        Assert.IsEmpty(project.GetProblems());
        Assert.Contains($".{text}<T>(typeof(T).Name)", string.Concat(GetGenerated(project)));
    }

    [TestMethod]
    public void AbstractMethodOfTheBase_IsNotCalled()
    {
        Assert.AreEqual(
            "First:int=0 Second:int=0",
            Read("""
                public abstract class Bare : Visual
                {
                    protected abstract override void VisitProperties(XenoAtom.UI.Inspection.PropertyVisitor visitor);
                }
                public partial class Knob : Bare
                {
                    [Bindable] public new partial int Position { get; set; }
                    [Bindable] public partial int First { get; set; }
                }
                public sealed partial class Dial : Knob, IReadable
                {
                    [Bindable] public partial int Second { get; set; }
                    public void Read(XenoAtom.UI.Inspection.PropertyVisitor visitor) => VisitProperties(visitor);
                }
                """));
    }

    [TestMethod]
    public void OnlyPublicProperties_AreShown()
    {
        Assert.AreEqual(
            "A:int=0 B:int=0! C:int=0! D:int=0!",
            Read("""
                public partial class Dial : Visual, IReadable
                {
                    [Bindable] public partial int A { get; set; }
                    [Bindable] public partial int B { get; private set; }
                    [Bindable] public partial int C { get; internal set; }
                    [Bindable] public partial int D { get; init; }
                    [Bindable] internal partial int E { get; set; }
                    [Bindable] protected partial int F { get; set; }
                    [Bindable] private partial Hidden G { get; set; }
                    private enum Hidden { }
                    public void Read(XenoAtom.UI.Inspection.PropertyVisitor visitor) => VisitProperties(visitor);
                }
                """));
    }

    [TestMethod]
    public void BaseClasses_ComeFirstAndOnce()
    {
        // Between them is a class without a property, and a property that is overridden.
        Assert.AreEqual(
            "Steps:int=0 Limit:int=7 Gain:int=0",
            Read("""
                public abstract partial class Knob : Visual
                {
                    [Bindable] public virtual partial int Steps { get; set; }
                    public abstract int Limit { get; set; }
                }
                public abstract class Between : Knob;
                public sealed partial class Dial : Between, IReadable
                {
                    [Bindable] public override partial int Steps { get; set; }
                    [Bindable] public override partial int Limit { get; set; } = 7;
                    [Bindable] public partial int Gain { get; set; }
                    public void Read(XenoAtom.UI.Inspection.PropertyVisitor visitor) => VisitProperties(visitor);
                }
                """));
    }

    [TestMethod]
    public void EachClass_TellsItsNameBeforeItsProperties()
        => Assert.AreEqual(
            "Knob Steps Dial Gain",
            new TestProject("""
                public partial class Knob : Visual
                {
                    [Bindable] public partial int Steps { get; set; }
                }
                public class Between : Knob;
                public sealed partial class Dial<T> : Between
                {
                    [Bindable] public partial T? Gain { get; set; }
                    public void Read(XenoAtom.UI.Inspection.PropertyVisitor visitor) => VisitProperties(visitor);
                }
                public sealed class Names : XenoAtom.UI.Inspection.PropertyVisitor
                {
                    public System.Collections.Generic.List<string> All { get; } = [];
                    public override void VisitType(string name) => All.Add(name);
                    public override void Visit<T>(Binding<T> property, XenoAtom.UI.Inspection.PropertyText<T> text) => All.Add(property.Accessor.Name);
                }
                public static class Program
                {
                    public static string Run()
                    {
                        var names = new Names();
                        new Dial<int>().Read(names);
                        return string.Join(" ", names.All[names.All.IndexOf("Knob")..]);
                    }
                }
                """).Run());

    [TestMethod]
    public void GenericAndNestedClasses_AreShown()
    {
        Assert.AreEqual(
            "Value:Int32=3 Maybe:Int32?=null Any:String=? Many:List<TAny>?=null? event:Color=Red",
            Read("""
                public static partial class Outer<T> where T : struct, System.Numerics.INumber<T>
                {
                    public enum Color { None, Red }
                    public partial record Middle
                    {
                        internal sealed partial class Inner<TAny> : Visual, IReadable where TAny : notnull
                        {
                            public Inner(T value, TAny any) => (Value, Any, @event) = (value, any, Color.Red);
                            [Bindable] public partial T Value { get; set; }
                            [Bindable] public partial T? Maybe { get; set; }
                            [Bindable] public partial TAny Any { get; set; }
                            [Bindable] public partial System.Collections.Generic.List<TAny>? Many { get; set; }
                            [Bindable] public partial Color @event { get; set; }
                            public void Read(XenoAtom.UI.Inspection.PropertyVisitor visitor) => VisitProperties(visitor);
                        }
                    }
                }
                """,
                "new Outer<int>.Middle.Inner<string>(3, \"\")"));
    }

    [TestMethod]
    [DataRow("", DisplayName = "Library")]
    [DataRow("[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"TestApp\")]", DisplayName = "Library that shows its internals")]
    public void ControlOfALibrary_CanBeDerivedFrom(string attribute)
    {
        // The compiler wants another accessibility for the method in each of these assemblies, so it is enough that all of it compiles.
        var library = new TestProject(attribute + """
            public partial class Knob<T> : Visual { [Bindable] public partial T? Item { get; set; } }
            public class Plain : Visual;
            """).ToLibrary();
        var app = new TestProject("""
            public partial class Dial : Knob<int> { [Bindable] public partial int Gain { get; set; } }
            public sealed partial class Large : Dial { [Bindable] public partial int Size2 { get; set; } }
            public sealed partial class Own : Plain { [Bindable] public partial int Count { get; set; } }
            """, library);
        Assert.HasCount(3, GetGenerated(app));
        Assert.AreEqual("", string.Join("\n", app.GetProblems()));
    }

    [TestMethod]
    [DataRow("int", "", "default", DisplayName = "None")]
    [DataRow("string", " = null!", "null", DisplayName = "Null")]
    [DataRow("double", " = 1", "1", DisplayName = "Integer for a double")]
    [DataRow("double", " = -Limit * 2", "-1.5D", DisplayName = "Constant")]
    [DataRow("double", " = double.NaN", "double.NaN", DisplayName = "Not a number")]
    [DataRow("float", " = float.NegativeInfinity", "float.NegativeInfinity", DisplayName = "Infinity")]
    [DataRow("decimal", " = 1.50m", "1.50M", DisplayName = "Decimal")]
    [DataRow("ulong", " = ulong.MaxValue", "18446744073709551615", DisplayName = "Largest number")]
    [DataRow("char", " = '\\''", "'\\''", DisplayName = "Letter")]
    [DataRow("string", " = \"a\\\"b\\n\"", "\"a\\\"b\\n\"", DisplayName = "Text")]
    [DataRow("DayOfWeek", " = DayOfWeek.Friday", "(global::System.DayOfWeek)(5)", DisplayName = "Enum")]
    [DataRow("DayOfWeek?", " = DayOfWeek.Friday", "(global::System.DayOfWeek)(5)", DisplayName = "Enum or null")]
    [DataRow("ThemeColor", " = ThemeColor.Accent", "global::XenoAtom.UI.ThemeColor.@Accent", DisplayName = "Static property")]
    [DataRow("T", " = T.MaxValue", "T.@MaxValue", DisplayName = "Of a type parameter")]
    [DataRow("T", " = default!", "default", DisplayName = "Default of a type parameter")]
    [DataRow("object", " = new()", null, DisplayName = "New object")]
    [DataRow("double", " = Math.Sqrt(2)", null, DisplayName = "Call")]
    [DataRow("string", " = Settings.Name", null, DisplayName = "Code of the app")]
    [DataRow("int", " = Settings.Count", null, DisplayName = "Field of the app")]
    [DataRow("string", " = string.Empty", "string.@Empty", DisplayName = "Empty text")]
    [DataRow("object", " = 1L", "(long)(1)", DisplayName = "Number as an object")]
    [DataRow("Size", " = (byte)1", "(byte)(1)", DisplayName = "Number that is converted")]
    [DataRow("int?", " = default(int?)", "default(int?)", DisplayName = "Default of a type")]
    [DataRow("DateTime", " = default(DateTime)", "default(global::System.DateTime)", DisplayName = "Default of another type")]
    public void Default_IsWrittenAsCode(string type, string initializer, string? expected)
    {
        var project = new TestProject($$"""
            public partial class Dial<T> : Visual where T : System.Numerics.INumber<T>, System.Numerics.IMinMaxValue<T>
            {
                private const double Limit = .75;
                [Bindable] public partial {{type}} Value { get; set; }{{initializer}}{{(initializer.Length > 0 ? ";" : "")}}
            }
            public readonly struct Size
            {
                public static implicit operator Size(byte value) => default;
                public static implicit operator Size(sbyte value) => default;
            }
            file static class Settings
            {
                public static readonly int Count = 3;
                public static string Name => "Name";
            }
            """);
        Assert.AreEqual("", string.Join("\n", project.GetProblems()));
        var code = string.Concat(GetGenerated(project));
        if (expected is null)
        {
            Assert.DoesNotContain("WithDefault", code);
        }
        else
        {
            Assert.Contains($".WithDefault({expected}));", code);
        }
    }

    [TestMethod]
    public void Default_OfAnAttribute_Wins()
    {
        var project = new TestProject("""
            public partial class Dial : Visual
            {
                public Dial() => (Gain, Day) = (double.NaN, DayOfWeek.Friday);
                [Bindable, System.ComponentModel.DefaultValue(double.NaN)] public partial double Gain { get; set; }
                [Bindable, System.ComponentModel.DefaultValue(DayOfWeek.Friday)] public partial DayOfWeek Day { get; set; }
            }
            """);
        Assert.AreEqual("", string.Join("\n", project.GetProblems()));
        var code = string.Concat(GetGenerated(project));
        Assert.Contains(".WithDefault(double.NaN));", code);
        Assert.Contains(".WithDefault((global::System.DayOfWeek)(5)));", code);
    }

    [TestMethod]
    [DataRow("DayOfWeek", "1", "unchecked((global::System.DayOfWeek)(1))")]
    [DataRow("DayOfWeek?", "1", "unchecked((global::System.DayOfWeek?)(1))")]
    [DataRow("float", "1.5", "unchecked((float)(1.5D))")]
    [DataRow("byte", "7", "unchecked((byte)(7))")]
    [DataRow("double", "7", "7")]
    [DataRow("string?", "null", "null")]
    [DataRow("int", "\"seven\"", null)]
    [DataRow("int", "null", null)]
    [DataRow("int", "typeof(int), \"77\"", null)]
    public void Default_OfAnAttribute_FitsTheProperty(string type, string value, string? expected)
    {
        var project = new TestProject($$"""
            public partial class Dial : Visual
            {
                [Bindable, System.ComponentModel.DefaultValue({{value}})] public partial {{type}} Value { get; set; }
            }
            """);
        Assert.AreEqual("", string.Join("\n", project.GetProblems()));
        var code = string.Concat(GetGenerated(project));
        if (expected is null)
        {
            Assert.DoesNotContain("WithDefault", code);
        }
        else
        {
            Assert.Contains($".WithDefault({expected}));", code);
        }
    }

    [TestMethod]
    public void OwnMethod_IsKept()
    {
        var source = """
            public partial class Dial : Visual, IReadable
            {
                [Bindable] public partial int A { get; set; }
                [Bindable] public partial int B { get; set; }
                protected override void VisitProperties(XenoAtom.UI.Inspection.PropertyVisitor visitor)
                {
                    base.VisitProperties(visitor);
                    visitor.Visit(Bind.B, XenoAtom.UI.Inspection.PropertyText.Number<int>("number"));
                }
                public void Read(XenoAtom.UI.Inspection.PropertyVisitor visitor) => VisitProperties(visitor);
            }
            """;
        Assert.AreEqual("B:number=0", Read(source));
        Assert.IsEmpty(GetGenerated(new TestProject(source + Reader)));
        Assert.AreEqual("B:number=0 C:int=0", Read(source + "public sealed partial class Large : Dial { [Bindable] public partial int C { get; set; } }", "new Large()"));
    }

    [TestMethod]
    public void OwnMethodThatIsOnlyDeclared_IsWritten()
    {
        Assert.AreEqual(
            "A:int=0",
            Read("""
                public sealed partial class Dial : Visual, IReadable
                {
                    [Bindable] public partial int A { get; set; }
                    protected override partial void VisitProperties(XenoAtom.UI.Inspection.PropertyVisitor visitor);
                    public void Read(XenoAtom.UI.Inspection.PropertyVisitor visitor) => VisitProperties(visitor);
                }
                """));
    }

    [TestMethod]
    [DataRow("public sealed partial class A { [Bindable] public partial int P { get; set; } }", DisplayName = "Not a visual")]
    [DataRow("public sealed partial class A : Visual { [Bindable] internal partial int P { get; set; } }", DisplayName = "Nothing public")]
    [DataRow("public partial class A : Visual { protected sealed override void VisitProperties(XenoAtom.UI.Inspection.PropertyVisitor visitor) { } } public sealed partial class B : A { [Bindable] public partial int P { get; set; } }", DisplayName = "Sealed")]
    public void ClassThatShowsNothing_HasNoMethod(string source)
    {
        var project = new TestProject(source);
        Assert.IsEmpty(GetGenerated(project));
        Assert.AreEqual("", string.Join("\n", project.GetProblems()));
    }

    [TestMethod]
    public void NamesThatDifferOnlyInTheCase_HaveTheirOwnFiles()
    {
        var project = new TestProject("""
            public sealed partial class Dial : Visual { [Bindable] public partial int A { get; set; } }
            public sealed partial class DIAL : Visual { [Bindable] public partial int B { get; set; } }
            """);
        Assert.HasCount(2, GetGenerated(project));
        Assert.AreEqual("", string.Join("\n", project.GetProblems()));
    }

    [TestMethod]
    public void ChangeSomewhereElse_WritesNothingAgain()
    {
        var project = new TestProject("public sealed partial class Dial : Visual { [Bindable] public partial int Gain { get; set; } }");
        var other = TestProject.Parse("public sealed partial class Other : Visual { [Bindable] public partial int Number { get; set; } }").WithFilePath("Other.cs");
        var types = GetResult(project.Driver.RunGenerators(project.Compilation.AddSyntaxTrees(other))).TrackedSteps[VisitPropertiesGenerator.TypesStep];
        var dial = types.SelectMany(static step => step.Outputs).Single(static output => output.Value.ToString()!.Contains("Dial", StringComparison.Ordinal));
        Assert.IsTrue(dial.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged, $"{dial.Reason}");
    }

    private static string Read(string source, string visual = "new Dial()") => new TestProject($$"""
        {{source}}{{Reader}}
        public static class Program
        {
            public static string Run()
            {
                var reader = new Reader();
                ((IReadable){{visual}}).Read(reader);
                return reader.ToString();
            }
        }
        """).Run();

    private static string[] GetGenerated(TestProject project) => [.. GetResult(project.Driver).GeneratedSources.Select(static source => source.SourceText.ToString())];

    private static GeneratorRunResult GetResult(GeneratorDriver driver)
        => driver.GetRunResult().Results.Single(static result => result.Generator.GetGeneratorType() == typeof(VisitPropertiesGenerator));
}
