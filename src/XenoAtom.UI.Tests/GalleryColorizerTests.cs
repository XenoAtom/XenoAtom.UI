// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Code;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>The colorizers of the gallery, which show how somebody writes one.</summary>
[TestClass]
public sealed class GalleryColorizerTests
{
    [TestMethod]
    [DataRow("var x = 12.5e-3f; // now", "K:var N:12.5e-3f C:// now")]
    [DataRow("a.is(1..2)", "M:is N:1 N:2")]
    [DataRow("int /* a */ b", "K:int C:/* a */")]
    [DataRow("public class Foo(Bar b) : Base", "K:public K:class T:Foo T:Bar T:Base")]
    [DataRow("sealed class A<T>(int b) : B(b), IC<T, D.E> where T : F, new() { G; }", "K:sealed K:class T:A T:T K:int T:B T:IC T:T T:D T:E K:where T:T T:F K:new")]
    [DataRow("private readonly Dictionary<string, List<Foo?>> _a = new Bar();", "K:private K:readonly T:Dictionary K:string T:List T:Foo K:new T:Bar")]
    [DataRow("Foo a = b.Get<Bar>(c < d, e > f);", "T:Foo M:Get T:Bar")]
    [DataRow("public Foo[,]? A(Bar? b, System.IO.Stream c)", "K:public T:Foo M:A T:Bar T:Stream")]
    [DataRow("if (A < B && C is D or E.F) A = B;", "K:if K:is T:D K:or")]
    [DataRow("public Foo this[int a] => A switch { _ => B };", "K:public T:Foo K:this K:int K:switch")]
    [DataRow("  [Foo(1), Bar]", "T:Foo N:1")]
    [DataRow("[assembly: Foo]", "K:assembly T:Foo")]
    [DataRow("[a.B, c]", "")]
    [DataRow("a = b ? C : D;", "")]
    [DataRow("/// <summary>A <see cref=\"Foo.Bar\"/> < b</summary>", "C:///  A:<summary> C:A  A:<see cref=\" T:Foo.Bar A:\"/> C: < b A:</summary>")]
    [DataRow("//// <a>", "C://// <a>")]
    [DataRow("#if DEBUG // yes", "D:#if DEBUG // yes")]
    [DataRow("f('\"', '\\'', \"\", \"a\\\"b\")", "M:f S:'\"' S:'\\'' S:\"\" S:\"a\\\"b\"")]
    [DataRow("\"not closed; var", "S:\"not closed; var")]
    [DataRow("$\"{a} {{no}} {(true ? \"x\" : f())}!\" + 1", "S:$\"{ S:} {{no}} { K:true S:\"x\" M:f S:}!\" N:1")]
    [DataRow("@\"C:\\\" + 1", "S:@\"C:\\\" N:1")]
    [DataRow("@\"a\"\"b\" + 1", "S:@\"a\"\"b\" N:1")]
    [DataRow("$$\"\"\"{\"a\": {{1}}}\"\"\" + 2", "S:$$\"\"\"{\"a\": {{ N:1 S:}}\"\"\" N:2")]
    [DataRow("'", "S:'")]
    [DataRow("\"\\", "S:\"\\")]
    [DataRow("@", "")]
    public void CSharp_InOneLine(string line, string expected) => Assert.AreEqual(expected, Describe(CSharpColorizer.Default, line));

    [TestMethod]
    public void CSharp_GoesOverLines()
    {
        Assert.AreEqual("K:var C:/* a|C:b|C:c */ N:1", Describe(CSharpColorizer.Default, "var /* a\nb\nc */ 1"));
        Assert.AreEqual("S:@\"a|S:b\"\" // c|S:\" N:1", Describe(CSharpColorizer.Default, "@\"a\nb\"\" // c\n\" 1"));
        Assert.AreEqual("S:\"\"\"\"|S:a \"\"\" b|S:  \"\"\"\" N:1", Describe(CSharpColorizer.Default, "\"\"\"\"\na \"\"\" b\n  \"\"\"\" 1"));
        Assert.AreEqual("S:$\"\"\"|S:a {|N:1|S:} b|S:\"\"\" K:is", Describe(CSharpColorizer.Default, "$\"\"\"\na {\n1\n} b\n\"\"\" is"));
        Assert.AreEqual("|", Describe(CSharpColorizer.Default, "\n"));
    }

    [TestMethod]
    [DataRow("{ \"a\\\"b\" : \"c\", \"d\": [-1.5e+3, true, null, x] } // e", "M:\"a\\\"b\" S:\"c\" M:\"d\" N:-1.5e+3 K:true K:null E:x C:// e")]
    [DataRow("/* a\nb */ 1", "C:/* a|C:b */ N:1")]
    [DataRow("\"a", "S:\"a")]
    public void Json(string text, string expected) => Assert.AreEqual(expected, Describe(JsonColorizer.Default, text));

    [TestMethod]
    [DataRow("<a b=\"1\" c='2'>x &amp; y</a>", "G:< K:a M:b S:\"1\" M:c S:'2' G:> N:&amp; G:</ K:a G:>")]
    [DataRow("<?xml version=\"1.0\"?><!-- a\nb --><c\n  d=\"1\n2\"/>", "G:<? K:xml M:version S:\"1.0\" G:> C:<!-- a|C:b --> G:< K:c|M:d S:\"1|S:2\" G:>")]
    [DataRow("<![CDATA[ <a> ]]>b & c", "S:<![CDATA[ <a> ]]>")]
    public void Xml(string text, string expected) => Assert.AreEqual(expected, Describe(XmlColorizer.Default, text));

    /// <summary>Somebody writes any text, and each part of it is a line for a moment.</summary>
    [TestMethod]
    public void AnyText_HasPartsInTheirOrder()
    {
        var random = new Random(5);
        const string Letters = "\"\"\"'{}$@/*\\#<>!-&;[]:. a1e+x\n";
        foreach (ITextColorizer colorizer in new ITextColorizer[] { CSharpColorizer.Default, JsonColorizer.Default, XmlColorizer.Default })
        {
            for (var i = 0; i < 20_000; i++)
            {
                var text = string.Create(random.Next(60), random, static (span, random) =>
                {
                    foreach (ref var c in span)
                    {
                        c = Letters[random.Next(Letters.Length)];
                    }
                });

                foreach (var line in Find(colorizer, text))
                {
                    var last = 0;
                    foreach (var span in line.Spans)
                    {
                        Assert.IsTrue(span.Start >= last && span.Length > 0 && span.End <= line.Text.Length, text);
                        last = span.End;
                    }
                }
            }
        }
    }

    private static string Describe(ITextColorizer colorizer, string text)
        => string.Join('|', Find(colorizer, text).Select(line => string.Join(' ', line.Spans.Select(span => $"{GetLetter(span.Kind)}:{line.Text.Substring(span.Start, span.Length)}"))));

    private static List<(string Text, List<TextColorSpan> Spans)> Find(ITextColorizer colorizer, string text)
    {
        var (result, state) = (new List<(string, List<TextColorSpan>)>(), default(TextColorState));
        foreach (var line in text.Split('\n'))
        {
            var spans = new List<TextColorSpan>();
            state = colorizer.ColorLine(line, state, new TextColorSpans(spans));
            result.Add((line, spans));
        }

        return result;
    }

    private static char GetLetter(TextColorKind kind) => kind switch { TextColorKind.Name => 'M', TextColorKind.CommentTag => 'A', TextColorKind.Sign => 'G', _ => kind.ToString()[0] };
}
