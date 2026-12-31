// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed partial class PropertyVisitorTests
{
    [TestMethod]
    public void Button_ShowsItsPropertiesAfterThoseOfVisual()
    {
        var lines = Lines.Read(new Button("Save"));
        var ofVisual = Lines.Read(new Plain());
        CollectionAssert.IsSubsetOf(
            new[] { "Name:string? = null", "IsEnabled:bool = True", "IsHovered:bool = False (read-only)", "Margin:InsetsF64 = 0, 0, 0, 0", "Width:double = NaN", "Size:SizeF64 = 0, 0 (read-only)" },
            ofVisual,
            string.Join("\n", ofVisual));
        CollectionAssert.AreEqual((string[])[.. ofVisual, "IsPressed:bool = False (read-only)", "Kind:ButtonKind = Normal", "IsChecked:bool? = null"], lines, string.Join("\n", lines));
    }

    [TestMethod]
    public void ControlOfAnotherAssembly_ShowsItsProperties()
    {
        var lines = Lines.Read(new Probe(10, 20.5));
        CollectionAssert.AreEqual((string[])[.. Lines.Read(new Plain()), "Wanted:SizeF64 = 10, 20.5", "Fill:ThemeColor = Accent"], lines, string.Join("\n", lines));
    }

    [TestMethod]
    public void AVisitor_BeginsInTheThreadOfTheUI()
    {
        using var app = TestApplication.Show(new Button("Save"));
        var button = app.Find<Button>().Visual;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Lines.Read(button);
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.Start();
        thread.Join();
        Assert.IsInstanceOfType<InvalidOperationException>(failure);
        Assert.IsNotEmpty(Lines.Read(button));
        Assert.ThrowsExactly<ArgumentNullException>(static () => Lines.Read(null!));
    }

    [TestMethod]
    public void NoVisitor_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(static () => new Probe(1, 1).VisitProperties(null!));
        Assert.ThrowsExactly<ArgumentNullException>(static () => new Button("a").VisitProperties(null!));
    }

    [TestMethod]
    [DataRow("en-US")]
    [DataRow("de-DE")]
    [DataRow("ar-SA")]
    [DataRow("sv-SE")]
    public void Values_ComeBackFromTheirText(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            Check(PropertyText.Number<double>("double"), 0, 4.5, -1e-300, 0.1 + 0.2, double.MaxValue, double.NaN, double.PositiveInfinity, double.NegativeInfinity);
            Check(PropertyText.Number<float>("float"), 0.1f, float.Epsilon);
            Check(PropertyText.Number<decimal>("decimal"), 1.50m, decimal.MinValue);
            Check(PropertyText.Number<int>("int"), 0, -7, int.MinValue, int.MaxValue);
            Check(PropertyText.Number<ulong>("ulong"), ulong.MaxValue);
            Check(PropertyText.Number<byte>("byte"), (byte)255);
            Check(PropertyText.Parsable<bool>("bool"), true, false);
            Check(PropertyText.Parsable<char>("char"), 'a', ' ', ',');
            Check(PropertyText.Parsable<string>("string"), "", " ", "null", "a\n\"b\"");
            Check(PropertyText.Enum<HorizontalAlignment>("HorizontalAlignment"), Enum.GetValues<HorizontalAlignment>());
            Check(PropertyText.Enum<FileAccess>("FileAccess"), FileAccess.Read, FileAccess.ReadWrite, default);
            Check(PropertyText.Enum<FileShare>("FileShare"), FileShare.Read | FileShare.Delete);
            Check(PropertyText.Parsable<InsetsF64>("InsetsF64"), new InsetsF64(1, 2.5, -3, 0.1));
            Check(PropertyText.Parsable<SizeF64>("SizeF64"), new SizeF64(1.5, 2));
            Check(PropertyText.Parsable<PointF64>("PointF64"), new PointF64(-1.5, 2));
            Check(PropertyText.Parsable<RectF64>("RectF64"), new RectF64(1, 2, 3.25, 4));
            Check(PropertyText.Parsable<Color>("Color"), default, Color.FromSrgb(0x33, 0x66, 0x99), Color.FromOklch(0.7, 0.3, 140));
            Check(PropertyText.Parsable<TimeSpan>("TimeSpan"), TimeSpan.FromTicks(1234567890123));
            Check(PropertyText.Parsable<DateTime>("DateTime"), new DateTime(2026, 12, 29, 22, 17, 26, DateTimeKind.Utc).AddTicks(1234567), new DateTime(2026, 6, 1));
            Check(PropertyText.Parsable<DateTimeOffset>("DateTimeOffset"), new DateTimeOffset(2026, 12, 29, 22, 17, 26, 123, TimeSpan.FromHours(5.5)));
            Check(PropertyText.Parsable<DateOnly>("DateOnly"), new DateOnly(2026, 12, 29));
            Check(PropertyText.Parsable<TimeOnly>("TimeOnly"), new TimeOnly(22, 17, 26, 123));
            Check(PropertyText.Parsable<Guid>("Guid"), new Guid("5e2b1c5a-6a3f-4c86-9d0a-3f0a3c6b2d11"));
            Check(PropertyText.NullableValue(PropertyText.Number<int>("int")), null, 5);
            Check(PropertyText.NullableReference(PropertyText.Parsable<string>("string")), null, "", "null");
            Check(PropertyText.Parsable<Range>("Range"), new Range(1, 4.5));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        static void Check<T>(PropertyText<T> text, params T[] values)
        {
            foreach (var value in values)
            {
                var written = text.Format(value);
                Assert.IsTrue(text.TryParse(written, out var read), $"{text.TypeName}: {written}");
                Assert.AreEqual(value, read, $"{text.TypeName}: {written}");
                Assert.AreEqual((value as DateTime?)?.Kind, (read as DateTime?)?.Kind);
            }
        }
    }

    [TestMethod]
    public void ThemeColor_IsWrittenByItsRole()
    {
        var text = PropertyText.Parsable<ThemeColor>("ThemeColor");
        foreach (var role in Enum.GetValues<ColorRole>().Where(static role => role != ColorRole.None))
        {
            Assert.IsTrue(text.TryParse(role.ToString(), out var color), $"{role}");
            Assert.AreEqual(role, color.Role);
            Assert.AreEqual(role.ToString(), text.Format(color));
        }

        Assert.AreEqual("Inherited", text.Format(default));
        ThemeColor blue = Color.FromSrgb(0x33, 0x66, 0x99);
        Assert.AreEqual("#336699", text.Format(blue));
        Assert.AreEqual(blue, ThemeColor.Parse("#336699"));
        Assert.AreEqual(ThemeColor.FaultInk, ThemeColor.Parse(" faultink "));
        Assert.ThrowsExactly<ArgumentNullException>(static () => ThemeColor.Parse(null!));
        foreach (var wrong in new[] { "", "None", "5", "99", "Ink, Key", "Inky", "#12" })
        {
            Assert.IsFalse(text.TryParse(wrong, out _), wrong);
            Assert.ThrowsExactly<FormatException>(() => ThemeColor.Parse(wrong));
        }

        Assert.IsFalse(text.TryParse(null, out _));
    }

    [TestMethod]
    public void WrongText_IsRefused()
    {
        Refuse(PropertyText.Number<double>("double"), null, "", "4,5", "1,000", "a", "1 2");
        Refuse(PropertyText.Number<int>("int"), null, "4.5", "2147483648", "1,000");
        Refuse(PropertyText.Number<uint>("uint"), "-1");
        Refuse(PropertyText.Parsable<bool>("bool"), null, "yes", "1");
        Refuse(PropertyText.Parsable<string>("string"), new string?[] { null });
        Refuse(PropertyText.Enum<HorizontalAlignment>("HorizontalAlignment"), null, "", "Middle", "99", "-1");
        Refuse(PropertyText.Enum<FileShare>("FileShare"), "1024");
        Refuse(PropertyText.Parsable<InsetsF64>("InsetsF64"), null, "1, 2, 3");
        Refuse(PropertyText.NullableValue(PropertyText.Number<int>("int")), "", "null");
        Refuse(PropertyText.DisplayOnly<object>("object"), null, "", "a");
        Refuse(PropertyText.NullableReference(PropertyText.DisplayOnly<object>("object")), null, "a");

        static void Refuse<T>(PropertyText<T> text, params string?[] inputs)
        {
            foreach (var input in inputs)
            {
                Assert.IsFalse(text.TryParse(input, out _), $"{text.TypeName}: {input ?? "null"}");
            }
        }
    }

    [TestMethod]
    public void DisplayOnly_IsShownInTheInvariantCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            var text = PropertyText.DisplayOnly<object?>("object?");
            Assert.IsFalse(text.CanParse);
            Assert.AreEqual("4.5", text.Format(4.5));
            Assert.IsNull(text.Format(null));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [TestMethod]
    public void NoTypeName_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(static () => PropertyText.Number<int>(null!));
        Assert.ThrowsExactly<ArgumentNullException>(static () => PropertyText.NullableValue<int>(null!));
        Assert.ThrowsExactly<ArgumentNullException>(static () => PropertyText.NullableReference<string>(null!));
    }

    /// <summary>A record of an app that reads and writes its text itself.</summary>
    /// <summary>A visual without properties of its own.</summary>
    private sealed class Plain : Visual;

    private readonly record struct Range(double From, double To) : IParsable<Range>, IFormattable
    {
        public override string ToString() => ToString(null, null);

        public string ToString(string? format, IFormatProvider? provider) => string.Create(provider, $"{From}..{To}");

        public static Range Parse(string s, IFormatProvider? provider) => TryParse(s, provider, out var range) ? range : throw new FormatException();

        public static bool TryParse(string? s, IFormatProvider? provider, out Range result)
        {
            result = default;
            if (s?.Split("..") is not [var from, var to] || !double.TryParse(from, provider, out var start) || !double.TryParse(to, provider, out var end))
            {
                return false;
            }

            result = new Range(start, end);
            return true;
        }
    }

    private sealed class Lines : PropertyVisitor
    {
        private readonly List<string> _lines = [];

        public static List<string> Read(Visual visual)
        {
            var lines = new Lines();
            lines.VisitProperties(visual);
            return lines._lines;
        }

        public override void Visit<T>(Binding<T> property, PropertyText<T> text)
            => _lines.Add($"{property.Accessor.Name}:{text.TypeName} = {text.Format(property.Peek()) ?? "null"}{(property.IsReadOnly ? " (read-only)" : "")}");
    }
}
