// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;
using static XenoAtom.UI.Tests.DocumentEditorTests;

namespace XenoAtom.UI.Tests;

/// <summary>What a code editor does with keys. In the texts, <c>|</c> is a caret, and <c>¦</c> is the other end of its selection.</summary>
[TestClass]
public sealed class CodeEditorTests
{
    private const KeyModifiers Ctrl = KeyModifiers.Control;
    private const KeyModifiers Shift = KeyModifiers.Shift;
    private const KeyModifiers Alt = KeyModifiers.Alt;

    [TestMethod]
    [DataRow("|", "    |")]
    [DataRow("ab|c", "ab  |c")]
    [DataRow("ab¦c|d", "ab  |d")]
    [DataRow("\t|x", "\t    |x")]
    [DataRow("a|\nabc|", "a   |\nabc |")]
    [DataRow("a¦b\nc|d\n\ne", "    a¦b\n    c|d\n\ne")]
    [DataRow("a¦b\n\ncd\n|e", "    a¦b\n\n    cd\n|e")]
    public void Tab_Indents(string before, string after) => Check(before, after, app => app.PressKey(Key.Tab));

    [TestMethod]
    [DataRow("    a|b", "a|b")]
    [DataRow("  a|b", "a|b")]
    [DataRow("\ta|b", "a|b")]
    [DataRow("  \ta|b", "a|b")]
    [DataRow("      ¦a\n   b|", "  ¦a\nb|")]
    [DataRow("  |  a", "|a")]
    [DataRow("a|", "a|")]
    public void ShiftTab_TakesAnIndentAway(string before, string after) => Check(before, after, app => app.PressKey(Key.Tab, Shift));

    [TestMethod]
    public void Tabs_CanBeWritten()
    {
        Check("|a", "\t|a", app => app.PressKey(Key.Tab), editor => editor.IndentsWithTabs = true);
        Check("¦a\nb|", "\t¦a\n\tb|", app => app.PressKey(Key.Tab), editor => editor.IndentsWithTabs = true);
        Check("a|", "a |", app => app.PressKey(Key.Tab), editor => editor.TabSize = 2);
    }

    /// <summary>Who has only a keyboard has to come out again.</summary>
    [TestMethod]
    public void EscAndTab_LeaveTheEditor()
    {
        var (editor, next) = (new CodeEditor(new TextDocument("one")), new Button("Next"));
        using var app = Start(new VStack(editor, next));
        app.PressKey(Key.Tab);
        Assert.AreEqual("    one", editor.Document.ToString());
        app.PressKey(Key.Escape);
        app.PressKey(Key.Tab);
        Assert.IsTrue(next.IsFocused);
        app.PressKey(Key.Tab, Shift);
        Assert.IsTrue(editor.IsFocused);
        app.PressKey(Key.Tab);
        Assert.IsTrue(editor.IsFocused);

        editor.IsReadOnly = true;
        app.PressKey(Key.Tab);
        Assert.IsTrue(next.IsFocused);

        // In a dialog Esc closes the dialog, so an app leaves Tab to it.
        (editor.IsReadOnly, editor.AcceptsTab) = (false, false);
        app.PressKey(Key.Tab, Shift);
        Assert.IsTrue(editor.IsFocused);
        app.PressKey(Key.Tab);
        Assert.IsTrue(next.IsFocused);
    }

    [TestMethod]
    [DataRow("a|", "a\n|")]
    [DataRow("  a|b", "  a\n  |b")]
    [DataRow("  a | b", "  a \n  |b")]
    [DataRow("  |a", "\n  |a")]
    [DataRow("  |  a", "  \n  |  a", DisplayName = "In the indent")]
    [DataRow("    |", "\n    |")]
    [DataRow("|a", "\n|a")]
    [DataRow("  if (a) {|", "  if (a) {\n      |")]
    [DataRow("  if (a) {|}", "  if (a) {\n      |\n  }")]
    [DataRow("  if (a) { | }", "  if (a) {\n      |\n  }")]
    [DataRow("f(|a)", "f(\n    |a)")]
    [DataRow(" a| | b", " a\n |\n |b")]
    [DataRow("  a¦b\nc|d", "  a\n  |d")]
    public void Enter_KeepsTheIndent(string before, string after)
    {
        if (before == "  |  a")
        {
            // The spaces before the caret go with it.
            after = "\n  |  a";
        }

        Check(before, after, app => app.PressKey(Key.Enter));
    }

    [TestMethod]
    [DataRow("|", "(", "(|)")]
    [DataRow("|a", "(", "(|a")]
    [DataRow("| a", "{", "{|} a")]
    [DataRow("f(|)", "[", "f([|])")]
    [DataRow("a¦b|c", "(", "a(¦b|)c")]
    [DataRow("a|b¦c", "\"", "a\"|b¦\"c")]
    [DataRow("|", "\"", "\"|\"")]
    [DataRow("don|", "'", "don'|")]
    [DataRow("\"|", "\"", "\"\"|")]
    [DataRow("|", "((", "((|))")]
    [DataRow("|", "()", "()|")]
    [DataRow("|", "(a)", "(a)|")]
    [DataRow("|", "\"a\"b", "\"a\"b|")]
    [DataRow("|)", ")", ")|)")]
    [DataRow("a|\nb|", "(", "a(|)\nb(|)")]
    [DataRow("a|\nb|", "(1)", "a(1)|\nb(1)|")]
    [DataRow("  {\n      a\n      |", "}", "  {\n      a\n  }|")]
    [DataRow("  { {\n } \n      |", "}", "  { {\n } \n  }|")]
    [DataRow("      |", "}", "      }|")]
    public void Brackets_ComeInPairs(string before, string text, string after) => Check(before, after, app => app.Type(text));

    [TestMethod]
    public void Backspace_TakesThePairThatCameByItself()
    {
        Check("a|", "a|", app =>
        {
            app.Type("(");
            app.PressKey(Key.Backspace);
        });
        Check("a(|)", "a|)", app => app.PressKey(Key.Backspace));

        // Whoever has been somewhere else writes the second one on purpose.
        Check("|\nb", "()|)\nb", app =>
        {
            app.Type("(");
            app.PressKey(Key.Down);
            app.PressKey(Key.Up);
            app.PressKey(Key.Right);
            app.PressKey(Key.Left);
            app.PressKey(Key.Home);
            app.PressKey(Key.Right);
            app.Type(")");
        });
        Check("|", "(|", app => app.Type("("), editor => editor.Brackets = "");
    }

    [TestMethod]
    [DataRow("        |a", "    |a")]
    [DataRow("      |a", "    |a")]
    [DataRow("  |a", "|a")]
    [DataRow("a   |b", "a  |b")]
    public void Backspace_GoesBackInTheIndent(string before, string after) => Check(before, after, app => app.PressKey(Key.Backspace));

    [TestMethod]
    [DataRow("a|b", "// a|b")]
    [DataRow("// a|b", "a|b")]
    [DataRow("//a|b", "a|b")]
    [DataRow("  ¦a\n\n    b|", "  // ¦a\n\n  //   b|")]
    [DataRow("  // ¦a\n\n  //   b|", "  ¦a\n\n    b|")]
    [DataRow("¦// a\nb|", "// ¦// a\n// b|")]
    [DataRow("|", "// |")]
    public void Lines_BecomeComments(string before, string after) => Check(before, after, app => app.PressKey(Key.Slash, Ctrl), editor => editor.LineComment = "//");

    [TestMethod]
    [DataRow("a\nb|\nc", "b|\na\nc", Key.Up)]
    [DataRow("a\nb|\nc", "a\nc\nb|", Key.Down)]
    [DataRow("a|\nb\nc", "a|\nb\nc", Key.Up)]
    [DataRow("a\nb\nc|", "a\nb\nc|", Key.Down)]
    [DataRow("a\nb¦b\nc|\nd", "b¦b\nc|\na\nd", Key.Up)]
    [DataRow("a\nb¦b\nc|\nd", "a\nd\nb¦b\nc|", Key.Down)]
    [DataRow("a\nb|\nc\nd|", "b|\na\nd|\nc", Key.Up)]
    [DataRow("a|\nb\nc|\nd", "b\na|\nd\nc|", Key.Down)]
    [DataRow("¦a\n|b\nc", "b\n¦a|\nc", Key.Down)]
    [DataRow("a\r\nb|", "b|\r\na", Key.Up)]
    public void Lines_Move(string before, string after, Key key) => Check(before, after, app => app.PressKey(key, Alt));

    [TestMethod]
    [DataRow("a\nb|\nc", "a\nb|\nb\nc", Key.Up)]
    [DataRow("a\nb|\nc", "a\nb\nb|\nc", Key.Down)]
    [DataRow("a¦a\nb|b", "aa\nbb\na¦a\nb|b", Key.Down)]
    [DataRow("a|\nb\nc|", "a\na|\nb\nc\nc|", Key.Down)]
    public void Lines_AreCopied(string before, string after, Key key) => Check(before, after, app => app.PressKey(key, Alt | Shift));

    [TestMethod]
    [DataRow("a\nb|\nc", "a\n|c")]
    [DataRow("a\nb|", "a|")]
    [DataRow("a|", "|")]
    [DataRow("a|a\nb\nc|c\nd", "|b\n|d")]
    [DataRow("¦a\nb\n|c", "|c")]
    public void Lines_AreDeleted(string before, string after) => Check(before, after, app => app.PressKey(Key.K, Ctrl | Shift));

    [TestMethod]
    public void Lines_BeginBesideTheCaret()
    {
        Check("  a|b\nc", "  ab\n  |\nc", app => app.PressKey(Key.Enter, Ctrl));
        Check("  a|b\nc", "  |\n  ab\nc", app => app.PressKey(Key.Enter, Ctrl | Shift));
        Check("a|\nb|", "a\n|\nb\n|", app => app.PressKey(Key.Enter, Ctrl));
    }

    [TestMethod]
    public void Lines_AreSelected()
    {
        Check("a|b\ncd\ne", "¦ab\n|cd\ne", app => app.PressKey(Key.L, Ctrl));
        Check("a|b\ncd\ne", "¦ab\ncd\n|e", app =>
        {
            app.PressKey(Key.L, Ctrl);
            app.PressKey(Key.L, Ctrl);
        });
    }

    [TestMethod]
    public void Carets_ComeAboveAndBelow()
    {
        Check("abc|d\ne\nfghi", "abc|d\ne|\nfgh|i", app =>
        {
            app.PressKey(Key.Down, Ctrl | Alt);
            app.PressKey(Key.Down, Ctrl | Alt);
        });
        Check("abcd\nef|gh", "ab|cd\nef|gh", app => app.PressKey(Key.Up, Ctrl | Alt));
        Check("abcd\nef|gh", "xab|cd\nxef|gh".Replace("x", "", StringComparison.Ordinal), app =>
        {
            app.PressKey(Key.Up, Ctrl | Alt);
            app.Type("1");
            app.PressKey(Key.Backspace);
        });
    }

    [TestMethod]
    public void Matches_AreSelectedOneAfterTheOther()
    {
        // From a caret it is a word, and from a selection it is any text.
        Check("fo|o food Foo foo\nfoo", "¦foo| food Foo ¦foo|\nfoo", app =>
        {
            app.PressKey(Key.D, Ctrl);
            app.PressKey(Key.D, Ctrl);
        });
        Check("¦foo| food foo", "¦foo| ¦foo|d foo", app => app.PressKey(Key.D, Ctrl));
        Check("foo ¦foo|", "¦foo| ¦foo|", app =>
        {
            app.PressKey(Key.D, Ctrl);
            app.PressKey(Key.D, Ctrl);
        });
        Check("fo|o food Foo foo\nfoo", "¦foo| food Foo ¦foo|\n¦foo|", app => app.PressKey(Key.L, Ctrl | Shift));
        Check("a |+ b", "a |+ b", app => app.PressKey(Key.D, Ctrl));
    }

    [TestMethod]
    [DataRow("|(a[b]c)", "(a[b]c)|")]
    [DataRow("(a[b]c)|", "|(a[b]c)")]
    [DataRow("(a[b|]c)", "(a|[b]c)")]
    [DataRow("(a", "(a")]
    public void Brackets_FindTheirPartner(string before, string after)
        => Check(before.Contains('|') ? before : "|" + before, after.Contains('|') ? after : "|" + after, app => app.PressKey(Key.Backslash, Ctrl | Shift));

    [TestMethod]
    public void BracketsInTexts_BelongToNobody()
    {
        var editor = new CodeEditor(new TextDocument("f(\")\", 1) // )\n)")) { Colorizer = Gallery.Code.CSharpColorizer.Default };
        using var app = Start(editor);
        Assert.AreEqual((1, 8), editor.FindPair(2));
        Assert.AreEqual((1, 8), editor.FindPair(9));
        Assert.IsNull(editor.FindPair(15));

        // The one in a text has no partner in the code.
        app.Run(() => editor.Document = new TextDocument("f(\"(\")"));
        app.Turn();
        Assert.IsNull(editor.FindPair(4));
        Assert.AreEqual((1, 5), editor.FindPair(6));
    }

    /// <summary>Each command is one step, and gives the carets back.</summary>
    [TestMethod]
    public void EachCommand_IsOneStep()
    {
        foreach (var (key, modifiers) in new[]
        {
            (Key.Tab, KeyModifiers.None), (Key.Tab, Shift), (Key.Enter, KeyModifiers.None), (Key.Slash, Ctrl), (Key.Up, Alt), (Key.Down, Alt), (Key.Up, Alt | Shift), (Key.Down, Alt | Shift),
            (Key.K, Ctrl | Shift), (Key.Enter, Ctrl), (Key.Enter, Ctrl | Shift), (Key.Backspace, KeyModifiers.None),
        })
        {
            const string text = "one\n    two¦ {\n    th|ree }\nfour|\n    five";
            Check(text, text, app =>
            {
                app.PressKey(key, modifiers);
                app.PressKey(Key.Z, Ctrl);
            }, editor => editor.LineComment = "#");
        }
    }

    [TestMethod]
    public void Commands_AreOff_WhenNobodyCanWrite()
    {
        const string text = "a\nb|\nc";
        foreach (var (key, modifiers) in new[] { (Key.Up, Alt), (Key.K, Ctrl | Shift), (Key.Slash, Ctrl), (Key.Enter, Ctrl), (Key.Down, Alt | Shift) })
        {
            Check(text, text, app => app.PressKey(key, modifiers), editor => (editor.IsReadOnly, editor.LineComment) = (true, "//"));
        }
    }

    /// <summary>Anybody can hit any key, with any carets. A step back then gives the text back.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public void RandomKeys_CanAllBeTakenBack(int seed)
    {
        var random = new Random(seed);
        const string first = "class A\n{\n    void F(int a)\n    {\n        // (\n        G(\"x\", [1, 2]);\n    }\n}\n\n\t\tend  ";
        var editor = new CodeEditor(new TextDocument(first)) { LineComment = "//", Colorizer = Gallery.Code.CSharpColorizer.Default };
        using var app = Start(editor);
        (Key Key, KeyModifiers Modifiers)[] keys =
        [
            (Key.Tab, 0), (Key.Tab, Shift), (Key.Enter, 0), (Key.Backspace, 0), (Key.Delete, 0), (Key.Slash, Ctrl), (Key.Up, Alt), (Key.Down, Alt), (Key.Up, Alt | Shift), (Key.Down, Alt | Shift),
            (Key.K, Ctrl | Shift), (Key.Enter, Ctrl), (Key.Enter, Ctrl | Shift), (Key.L, Ctrl), (Key.Up, Ctrl | Alt), (Key.Down, Ctrl | Alt), (Key.D, Ctrl), (Key.L, Ctrl | Shift), (Key.Backslash, Ctrl | Shift),
            (Key.Left, 0), (Key.Right, Shift), (Key.Up, 0), (Key.Down, Shift), (Key.Home, 0), (Key.End, 0), (Key.Escape, 0), (Key.Z, Ctrl), (Key.Y, Ctrl),
        ];
        for (var i = 0; i < 1500; i++)
        {
            if (random.Next(3) == 0)
            {
                app.Type("(){}[]\"' ax"[random.Next(11)].ToString());
            }
            else
            {
                var (key, modifiers) = keys[random.Next(keys.Length)];
                if (editor.Document.Length > 5000 && key is Key.Down or Key.Up && modifiers == (Alt | Shift))
                {
                    continue;
                }

                app.PressKey(key, modifiers);
                app.Run(() => editor.Focus());
            }
        }

        while (editor.Document.CanUndo)
        {
            app.PressKey(Key.Z, Ctrl);
        }

        Assert.AreEqual(first, editor.Document.ToString());
    }

    private static void Check(string before, string after, Action<TestApplication> act, Action<CodeEditor>? prepare = null)
    {
        var (text, carets) = Read(before);
        var editor = new CodeEditor(new TextDocument(text));
        prepare?.Invoke(editor);
        using var app = Start(editor);
        app.Run(() => editor.Select(carets, 0));
        act(app);
        app.Turn();
        Assert.AreEqual(after.Replace("\r", "R", StringComparison.Ordinal), Write(editor).Replace("\r", "R", StringComparison.Ordinal), $"from {before}");
    }

    private static (string Text, EditorCaret[] Carets) Read(string marked)
    {
        var (text, carets, anchor) = (new StringBuilder(), new List<EditorCaret>(), -1);
        for (var i = 0; i < marked.Length; i++)
        {
            if (marked[i] is not ('|' or '¦'))
            {
                text.Append(marked[i]);
                continue;
            }

            // The first one of a pair is a caret of its own only when no ¦ comes before the next |.
            var other = marked.AsSpan(i + 1).IndexOfAny('|', '¦');
            var isPair = anchor < 0 && (marked[i] == '¦' || (other >= 0 && marked[i + 1 + other] == '¦' && !IsStart(marked, i + 1 + other)));
            if (isPair)
            {
                anchor = i;
                continue;
            }

            if (anchor >= 0)
            {
                var start = text.Length - (i - anchor - 1);
                carets.Add(marked[i] == '|' ? new EditorCaret(start, text.Length) : new EditorCaret(text.Length, start));
                anchor = -1;
            }
            else
            {
                carets.Add(new EditorCaret(text.Length));
            }
        }

        return (text.ToString(), [.. carets]);

        // Whether a ¦ begins a selection: then a | follows it.
        static bool IsStart(string marked, int index) => marked.AsSpan(index + 1).IndexOfAny('|', '¦') is >= 0 and var next && marked[index + 1 + next] == '|';
    }

    private static string Write(CodeEditor editor)
    {
        var text = new StringBuilder(editor.Document.ToString());
        for (var i = editor.CaretCount - 1; i >= 0; i--)
        {
            var caret = editor.GetCaret(i);
            if (caret.IsEmpty)
            {
                text.Insert(caret.Position, '|');
            }
            else
            {
                text.Insert(caret.End, caret.Position == caret.End ? '|' : '¦').Insert(caret.Start, caret.Position == caret.End ? '¦' : '|');
            }
        }

        return text.ToString();
    }
}
