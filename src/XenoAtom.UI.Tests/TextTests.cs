// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class TextTests
{
    [TestMethod]
    [DataRow("en-US")]
    [DataRow("fr-FR")]
    public void UIText_WritesWhatAStringWrites(string culture)
    {
        CultureInfo.CurrentCulture = new CultureInfo(culture);
        var (number, date, name, nothing) = (1234.5678, new DateTime(2026, 12, 29), "name", (string?)null);
        Assert.AreEqual($"", Write($""));
        Assert.AreEqual($"{number}|{number:F1}|{number,12:N2}|{number,-12:N2}|", Write($"{number}|{number:F1}|{number,12:N2}|{number,-12:N2}|"));
        Assert.AreEqual($"{date:D} {name,6}{nothing}{nothing,3}{name.AsSpan(1)}{DayOfWeek.Friday}", Write($"{date:D} {name,6}{nothing}{nothing,3}{name.AsSpan(1)}{DayOfWeek.Friday}"));

        var large = new string('x', 5000);
        Assert.AreEqual($"{large}{number,400}{large}", Write($"{large}{number,400}{large}"));
        Assert.AreEqual("plain", Write("plain"));
        Assert.AreEqual("", Write((string?)null));
    }

    [TestMethod]
    public void UIText_CanBeUsedInAnotherOne()
    {
        Assert.AreEqual("1 (2) 3", Write($"{1} ({Write($"{2}")}) {3}"));
    }

    [TestMethod]
    public void TextBlock_FollowsItsSource()
    {
        var (count, isLong) = (new State<int>(1), new State<bool>(false));
        var text = new TextBlock(() => isLong.Value ? $"{count.Value} files are there" : "none");
        using var app = new TestApplication(() => new Window("Test") { Content = text });
        var node = app.Find(Role.Text);
        Assert.AreEqual("none", node.Name);
        var width = text.Size.Width;
        isLong.Value = true;
        app.Turn();
        Assert.AreEqual("1 files are there", node.Name);
        Assert.IsTrue(text.Size.Width > width);
        count.Value = 2;
        app.Turn();
        Assert.AreEqual("2 files are there", node.Name);

        text.Source = null;
        text.Text = "fixed";
        app.Turn();
        Assert.AreEqual("fixed", node.Name);
    }

    [TestMethod]
    public void Kind_ComesFromTheVisualAround()
    {
        var (plain, large) = (new TextBlock("Text"), new TextBlock("Text") { Kind = TextKind.Headline });
        using var app = new TestApplication(() => new Window("Test") { Content = new VStack(plain, large) });
        Assert.AreEqual(18, plain.Size.Height);
        Assert.AreEqual(32, large.Size.Height);
        plain.Kind = TextKind.Overline;
        app.Turn();
        Assert.AreEqual(16, plain.Size.Height);
        Assert.AreEqual("Text", app.Window.GetSemanticTree().Children[0].Name, "The capitals are only for the eye.");
    }

    private static string Write(UIText text)
    {
        var result = text.ToString();
        text.Dispose();
        return result;
    }
}
