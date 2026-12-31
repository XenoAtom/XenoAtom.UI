// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Generators.Tests;

/// <summary>A constructor gives a property of the base class another default, and tools have to know it.</summary>
[TestClass]
public sealed class InheritedDefaultTests
{
    private const string Reader = """

        public sealed class Reader : XenoAtom.UI.Inspection.PropertyVisitor
        {
            private readonly System.Text.StringBuilder _text = new();
            public override void Visit<T>(Binding<T> property, XenoAtom.UI.Inspection.PropertyText<T> text) { }
            public override void VisitDefault<T>(Binding<T> property, XenoAtom.UI.Inspection.PropertyText<T> text)
                => _text.Append(text.TryGetDefault(out var start) ? $"{property.Accessor.Name}={text.Format(start)} " : "? ");
            public override string ToString() => _text.ToString().TrimEnd();
        }
        public static class Program
        {
            public static string Run()
            {
                var reader = new Reader();
                new Dial().Read(reader);
                return reader.ToString();
            }
        }
        """;

    [TestMethod]
    [DataRow("public Dial() { HorizontalAlignment = HorizontalAlignment.Stretch; this.ClipToBounds = true; }", "HorizontalAlignment=Stretch ClipToBounds=True", DisplayName = "Statements")]
    [DataRow("public Dial() => (Width, Name) = (12, \"dial\");", "Width=12 Name=dial", DisplayName = "Several at once")]
    [DataRow("public Dial() { Width = 12; } public Dial(int width) { Width = 12; MinWidth = 3; }", "Width=12", DisplayName = "What each constructor sets")]
    [DataRow("public Dial() { Width = 12; } public Dial(int width) { Width = 13; }", "", DisplayName = "Constructors that differ")]
    [DataRow("public Dial() { Width = 12; Height = 5; } public Dial(int width) : this() { Width = width; }", "Height=5", DisplayName = "One that calls another")]
    [DataRow("public Dial(int width) : this() { Width = width; } public Dial() { Width = 12; Height = 5; }", "Height=5", DisplayName = "One that calls a later one")]
    [DataRow("public Dial() { Width = 12; if (Height > 3) Width = 13; }", "", DisplayName = "In an if")]
    [DataRow("public Dial() { Width = System.Math.Sqrt(2); }", "", DisplayName = "Made by code")]
    [DataRow("public Dial() { Children2 = 3; Place = 4; } public int Children2 { get; set; } [Bindable] public partial int Place { get; set; }", "", DisplayName = "Own properties")]
    [DataRow("public Dial() { _ = new TextBlock { Width = 12 }; }", "", DisplayName = "Of another visual")]
    public void Default_IsWhatTheConstructorsSet(string members, string expected)
        => Assert.AreEqual(expected, new TestProject($$"""
            public sealed partial class Dial : Visual
            {
                {{members}}
                public void Read(XenoAtom.UI.Inspection.PropertyVisitor visitor) => VisitProperties(visitor);
            }{{Reader}}
            """).Run());

    [TestMethod]
    public void LastClass_Wins()
        => Assert.AreEqual("Width=12 Width=13", new TestProject($$"""
            public partial class Knob : Visual
            {
                public Knob() => Width = 12;
            }
            public sealed partial class Dial : Knob
            {
                public Dial() => Width = 13;
                public void Read(XenoAtom.UI.Inspection.PropertyVisitor visitor) => VisitProperties(visitor);
            }{{Reader}}
            """).Run());

    [TestMethod]
    [DataRow("public sealed class Dial : Visual { public Dial() => Width = 12; }", DisplayName = "Not partial")]
    [DataRow("public class Outer { public sealed partial class Dial : Visual { public Dial() => Width = 12; } }", DisplayName = "In a class that is not partial")]
    [DataRow("public class Base { public int Width { get; set; } } public sealed partial class Dial : Base { public Dial() => Width = 12; }", DisplayName = "No visual")]
    public void ClassThatCannotHaveTheMethod_IsLeftAsItIs(string source) => Assert.IsEmpty(new TestProject(source).GetProblems());
}
