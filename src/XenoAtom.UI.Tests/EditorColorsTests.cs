// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Globalization;
using XenoAtom.Drawing;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>The colors of an editor, from a colorizer that is quick and from one that takes its time.</summary>
[TestClass]
public sealed class EditorColorsTests
{
    [TestMethod]
    public void Spans_KeepTheStyleAndTheLexicalKind()
    {
        var spans = new List<TextColorSpan>();
        var colors = new TextColorSpans(spans);
        Assert.IsTrue(colors.IsRequested);
        Assert.IsFalse(default(TextColorSpans).IsRequested);
        var literal = new TextColorSpan(1, 2, TextColorKind.String) { Color = ThemeColor.CodeName, Weight = 700 };
        colors.Add(literal);
        colors.Add(literal with { Start = 3 });
        colors.Add(literal with { Start = 5, Weight = 0 });
        colors.Add(literal with { Start = 7, Kind = TextColorKind.Plain });
        Assert.HasCount(3, spans);
        Assert.AreEqual(literal with { Length = 4 }, spans[0]);
        Assert.AreEqual(0, spans[1].Weight);
        Assert.AreEqual(TextColorKind.Plain, spans[2].Kind);
    }

    [TestMethod]
    public void ALetter_HasItsColorInTheSameFrame()
    {
        var editor = new CodeEditor(new TextDocument("one\ntwo\nthree")) { Colorizer = new CommentColorizer(isQuick: true) };
        using var app = DocumentEditorTests.Start(editor);
        Assert.AreEqual("||", Describe(editor));
        app.Type("#");
        Assert.AreEqual("0+4||", Describe(editor));

        // What is open goes on in the lines below, and a mark there ends it.
        app.PressKey(Key.Down);
        app.PressKey(Key.Home);
        app.Type("(");
        Assert.AreEqual("0+4|0+4|0+5", Describe(editor));
        app.PressKey(Key.End);
        app.Type(")");
        Assert.AreEqual("0+4|0+5|", Describe(editor));
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("0+4||", Describe(editor));
    }

    [TestMethod]
    public void AnotherColorizer_ColorsAllAgain()
    {
        var editor = new CodeEditor(new TextDocument("#a\n#b"));
        using var app = DocumentEditorTests.Start(editor);
        Assert.AreEqual("|", Describe(editor));
        editor.Colorizer = new CommentColorizer(isQuick: true);
        app.Turn();
        Assert.AreEqual("0+2|0+2", Describe(editor));
        editor.Document = new TextDocument("#abc\nd");
        app.Turn();
        Assert.AreEqual("0+4|", Describe(editor));
        editor.Colorizer = null;
        app.Turn();
        Assert.AreEqual("|", Describe(editor));
    }

    /// <summary>Nobody has been at the start of the line yet, so its state is a guess at first.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AfterAJump_TheColorsBecomeRight(bool isQuick)
    {
        var text = "(\n" + string.Concat(Enumerable.Repeat("a line of text\n", 200_000));
        var editor = new CodeEditor(new TextDocument(text)) { Colorizer = new CommentColorizer(isQuick) };
        using var app = DocumentEditorTests.Start(editor);
        editor.GoTo(199_990);
        app.WaitUntil(() => editor.Colors.IsDone);
        Assert.IsTrue(editor.Lines.Shown.Length > 5);
        foreach (var line in editor.Lines.Shown)
        {
            Assert.HasCount(line.Length > 0 ? 1 : 0, line.Colors.Spans, $"line {line.Index}");
        }

        // The end of the comment is far above.
        editor.Edit([new TextEdit(1, 0, ")")]);
        app.WaitUntil(() => editor.Colors.IsDone);
        foreach (var line in editor.Lines.Shown)
        {
            Assert.IsEmpty(line.Colors.Spans);
        }
    }

    /// <summary>A comment that begins above the view ends below it, before the next line whose state the editor remembers. So this state is as before.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AChangeAboveTheView_ChangesTheColorsInIt(bool isQuick)
    {
        foreach (var lineCount in new[] { 300, 62 })
        {
            var editor = new CodeEditor(new TextDocument(string.Join('\n', Enumerable.Range(1, lineCount).Select(static line => line == 60 ? ")" : "text")))) { Colorizer = new CommentColorizer(isQuick), Height = 200 };
            using var app = DocumentEditorTests.Start(editor);
            app.Run(() => editor.GoTo(45));
            app.WaitUntil(() => editor.Colors.IsDone);
            Assert.IsGreaterThan(20, editor.Lines.Shown[0].Index);
            foreach (var (edit, count) in new[] { (new TextEdit(5, 0, "("), 1), (new TextEdit(5, 1, ""), 0) })
            {
                app.Run(() => editor.Document.Replace(edit.Start, edit.Length, edit.Text));
                app.WaitUntil(() => editor.Colors.IsDone);
                Assert.HasCount(count, editor.Lines.Shown[0].Colors.Spans, $"{lineCount} lines");
            }
        }
    }

    /// <summary>After any edits, the colors are those of the text read from its start.</summary>
    [TestMethod]
    [DataRow(1, true)]
    [DataRow(2, false)]
    [DataRow(3, true)]
    [DataRow(4, false)]
    public void RandomEdits_LeaveTheRightColors(int seed, bool isQuick)
    {
        var random = new Random(seed);
        string[] pieces = ["", "(", ")", "#", "\n", "\r\n", "word", "a # b\n(c\nd) e\n", "((\n\n))"];
        var editor = new CodeEditor(new TextDocument(string.Concat(Enumerable.Repeat("a line # end\n( open\nshut ) x\n", 100)))) { Colorizer = new CommentColorizer(isQuick), WrapsLines = seed > 2 };
        using var app = DocumentEditorTests.Start(editor);
        for (var step = 0; step < 300; step++)
        {
            app.Run(() =>
            {
                var document = editor.Document;
                switch (random.Next(8))
                {
                    case 0:
                        document.Undo();
                        break;
                    case 1:
                        editor.GoTo(random.Next(document.LineCount) + 1);
                        break;
                    default:
                        var start = random.Next(document.Length + 1);
                        document.Replace(start, Math.Min(random.Next(random.Next(60) + 1), document.Length - start), pieces[random.Next(pieces.Length)]);
                        break;
                }
            });

            if (step % 3 == 0)
            {
                app.WaitUntil(() => editor.Colors.IsDone);
                Verify(step);
            }
        }

        void Verify(int step)
        {
            var (model, state) = (new List<string>(), 0);
            for (var i = 0; i < editor.Document.LineCount; i++)
            {
                var line = editor.Document.GetLine(i);
                model.Add(FindComments(editor.Document.GetText(line.Start, line.Length), ref state));
            }

            foreach (var line in editor.Lines.Shown)
            {
                Assert.AreEqual(model[line.Index], string.Join(',', line.Colors.Spans.Select(static span => FormattableString.Invariant($"{span.Start}+{span.Length}"))), $"line {line.Index} after step {step} of the seed {seed}");
            }
        }

        // Letter by letter, so that it shares nothing with the colorizer.
        static string FindComments(string line, ref int state)
        {
            var spans = new List<(int Start, int End)>();
            var (start, isRest) = (state == 1 && line.Length > 0 ? 0 : -1, false);
            for (var i = 0; i < line.Length; i++)
            {
                if (start < 0 && (line[i] is '#' or '('))
                {
                    (start, isRest) = (i, line[i] == '#');
                    state = isRest ? 0 : 1;
                }
                else if (start >= 0 && !isRest && line[i] == ')')
                {
                    Add(start, i + 1);
                    (start, state) = (-1, 0);
                }
            }

            if (start >= 0)
            {
                Add(start, line.Length);
            }

            return string.Join(',', spans.Select(static span => FormattableString.Invariant($"{span.Start}+{span.End - span.Start}")));

            void Add(int first, int end)
            {
                // Two that touch each other are one.
                if (spans is [.., var last] && last.End == first)
                {
                    spans[^1] = (last.Start, end);
                }
                else
                {
                    spans.Add((first, end));
                }
            }
        }
    }

    [TestMethod]
    public void Brackets_DoNotUseUnclassifiedTextWhileAWorkerRuns()
    {
        var colorizer = new CommentColorizer(isQuick: false);
        var editor = new CodeEditor(new TextDocument("{}")) { Colorizer = colorizer };
        using var app = DocumentEditorTests.Start(editor);
        app.WaitUntil(() => editor.Colors.IsDone);
        Assert.AreEqual((0, 1), editor.FindPair(1));
        using (colorizer.Hold())
        {
            app.Type("#");
            Assert.IsNull(editor.FindPair(2));
        }

        app.WaitUntil(() => editor.Colors.IsDone);
        Assert.IsNull(editor.FindPair(2));
    }

    [TestMethod]
    public void APaletteOfAColorizer_CanBeRead()
    {
        foreach (var theme in new[] { Theme.Aubade, Theme.Nocturne })
        {
            foreach (var wanted in new[] { "#000000", "#FFFFFF", "#D4D4D4", "#569CD6", "#AE81FFA0", "#FFFFFF20", "#00000020" })
            {
                var ink = theme[CodeInks.Get(ThemeColor.Parse(wanted), ThemeColor.OkInk, theme, ThemeColor.Plate)];
                Assert.AreEqual(1f, ink.A);
                Assert.IsGreaterThanOrEqualTo(4.5, ThemeColors.GetContrast(ink, theme[ThemeColor.Plate]), $"{wanted} in {theme.Name}");
            }

            Assert.AreEqual(ThemeColor.CodeName, CodeInks.Get(ThemeColor.CodeName, ThemeColor.OkInk, theme, ThemeColor.Plate));
        }

        Assert.AreEqual(ThemeColor.OkInk, CodeInks.Get(ThemeColor.Parse("#FFFFFF"), ThemeColor.OkInk, Theme.Marcato, ThemeColor.Plate));
        // A theme role, such as a formula reference's frame, already has a high-contrast color.
        Assert.AreEqual(ThemeColor.Chart1, CodeInks.Get(ThemeColor.Chart1, ThemeColor.Inherited, Theme.Marcato, ThemeColor.Plate));
    }

    [TestMethod]
    public void ThemeOfTheWindow_ChangesAPaletteThatIsSeen()
    {
        var editor = new CodeEditor(new TextDocument("dark\nlight")) { Colorizer = new PaletteColorizer() };
        using var app = DocumentEditorTests.Start(editor);
        foreach (var theme in new[] { Theme.Aubade, Theme.Nocturne })
        {
            foreach (var ink in Use(theme))
            {
                Assert.IsGreaterThanOrEqualTo(4.5, ThemeColors.GetContrast(theme[ink], theme[ThemeColor.Plate]), theme.Name);
            }
        }

        CollectionAssert.AreEqual(new[] { ThemeColor.OkInk, ThemeColor.OkInk }, Use(Theme.Marcato));

        ThemeColor[] Use(Theme theme)
        {
            app.Run(() => app.Window.Use(theme));
            app.Turn();
            var spans = new List<TextSpan>();
            foreach (var line in editor.Lines.Shown)
            {
                editor.Lines.FindColors!(line, line.Parts[0], spans);
            }

            Assert.HasCount(2, spans);
            return [.. spans.Select(static span => span.Color)];
        }
    }

    /// <summary>The colors are the ones of before, so no letter needs another picture. The mark of the pair does, because it could not be there while nobody knew this.</summary>
    [TestMethod]
    public void MarkedPair_ComesBackWhenTheColorsAreTheSame()
    {
        var colorizer = new CommentColorizer(isQuick: false);
        var editor = new CodeEditor(new TextDocument("{ }")) { Colorizer = colorizer };
        using var app = DocumentEditorTests.Start(editor);
        app.WaitUntil(() => editor.Colors.IsDone);
        app.Run(() => editor.GoTo(1, 2));
        Assert.AreEqual((0, 2), editor.FindMarkedPair());
        int pending;
        using (colorizer.Hold())
        {
            app.PressKey(Key.Delete);
            Assert.IsNull(editor.FindMarkedPair());
            pending = editor.LinesVersion;
        }

        app.WaitUntil(() => editor.Colors.IsDone);
        app.Turn();
        Assert.AreEqual((0, 1), editor.FindMarkedPair());
        Assert.AreNotEqual(pending, editor.LinesVersion, "The marks are drawn again.");

        // Nothing goes on after that.
        var last = editor.LinesVersion;
        app.Turn();
        Assert.AreEqual(last, editor.LinesVersion);
    }

    [TestMethod]
    public void OldColors_MoveWithTheText_UntilTheNewOnesCome()
    {
        var colorizer = new CommentColorizer(isQuick: false);
        var editor = new CodeEditor(new TextDocument("ab #cd\n#ef")) { Colorizer = colorizer };
        using var app = DocumentEditorTests.Start(editor);
        app.WaitUntil(() => editor.Colors.IsDone);
        Assert.AreEqual("3+3|0+3", Describe(editor));

        using (colorizer.Hold())
        {
            app.Type("xy");
            Assert.AreEqual("5+3|0+3", Describe(editor));
            app.PressKey(Key.Delete);
            Assert.AreEqual("4+3|0+3", Describe(editor));
            editor.GoTo(1, 6);
            app.Type("--");
            Assert.AreEqual("4+5|0+3", Describe(editor));
            editor.GoTo(1, 1);
            app.Type("#");
        }

        app.WaitUntil(() => editor.Colors.IsDone);
        Assert.AreEqual("0+10|0+3", Describe(editor));
    }

    /// <summary>What comes for an old text is not shown for the new one, and the new one does not wait for the end of the old work.</summary>
    [TestMethod]
    public void WorkForAnOldText_Ends()
    {
        var colorizer = new CommentColorizer(isQuick: false);
        var editor = new CodeEditor(new TextDocument(string.Concat(Enumerable.Repeat("#a\n", 100_000)))) { Colorizer = colorizer };
        using var app = DocumentEditorTests.Start(editor);
        app.WaitUntil(() => colorizer.CallCount > 0);
        editor.Document = new TextDocument("b\n#c");
        app.WaitUntil(() => editor.Colors.IsDone);
        Assert.AreEqual("|0+2", Describe(editor));

        // The old work can still be in its last line when the new one begins.
        Assert.IsLessThanOrEqualTo(2, colorizer.MostAtOnce);
    }

    [TestMethod]
    public void AColorizerWithAnError_LeavesTheTextWithoutColors()
    {
        var errors = new ConcurrentQueue<Exception>();
        foreach (var isQuick in new[] { true, false })
        {
            var editor = new CodeEditor(new TextDocument("one\ntwo")) { Colorizer = new FailingColorizer(isQuick) };
            using var app = DocumentEditorTests.Start(editor);
            app.Application.Failed += errors.Enqueue;
            editor.Document.Insert(0, "!");
            app.WaitUntil(() => !errors.IsEmpty);
            app.Type("a");
            Assert.AreEqual("!aone\ntwo", editor.Document.ToString());
            Assert.HasCount(1, errors);
            errors.Clear();
        }
    }

    /// <summary>The error comes while the glyphs are made, after the first characters have had their colors.</summary>
    [TestMethod]
    public void AColorizerWithAnErrorFarBehind_IsNotAskedAgain()
    {
        var errors = new ConcurrentQueue<Exception>();
        var line = new string('a', 18_000) + "\n";
        var editor = new CodeEditor { Colorizer = new FailingColorizer(isQuick: true) };
        using var app = DocumentEditorTests.Start(editor);
        app.Application.Failed += errors.Enqueue;
        app.Run(() => editor.Document = new TextDocument(line + line + "!"));
        app.WaitUntil(() => !errors.IsEmpty);
        app.Type("a");
        app.Turn();
        Assert.HasCount(1, errors);
        Assert.IsNull(editor.Lines.FindColors);
    }

    /// <summary>The text has the colors that it had, until the colorizer has an error. Then no part of it has some.</summary>
    [TestMethod]
    public void AColorizerWithAnError_LeavesNoOldColors()
    {
        var errors = new ConcurrentQueue<Exception>();
        var editor = new CodeEditor(new TextDocument("one\ntwo")) { Colorizer = new FailingColorizer(isQuick: false) };
        using var app = DocumentEditorTests.Start(editor);
        app.Application.Failed += errors.Enqueue;
        app.WaitUntil(() => editor.Colors.IsDone);
        var made = editor.Lines.MadeCount;
        app.Run(() => editor.Document.Insert(4, "!"));
        app.WaitUntil(() => !errors.IsEmpty);
        app.Turn();
        Assert.IsNull(editor.Lines.FindColors);
        foreach (var line in editor.Lines.Shown)
        {
            Assert.IsFalse(line.IsOld, $"line {line.Index}");
        }

        // The line with the change for its letter, and then both without colors.
        Assert.AreEqual(3, editor.Lines.MadeCount - made);
    }

    /// <summary>A letter goes into the nodes that are there, and another thread must not read them then.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ALetter_LeavesTheTextOfTheOtherThread(bool isQuick)
    {
        // For a quick one, the rest of a long text is the work of another thread.
        var colorizer = new CommentColorizer(isQuick);
        var editor = new CodeEditor(new TextDocument("a\n" + (isQuick ? string.Concat(Enumerable.Repeat("a line of text\n", 20_000)) : ""))) { Colorizer = colorizer };
        using var app = DocumentEditorTests.Start(editor);
        app.WaitUntil(() => editor.Colors.IsDone);
        app.Type(isQuick ? "(" : "a");
        app.WaitUntil(() => editor.Colors.IsDone);
        using (isQuick ? null : colorizer.Hold())
        {
            app.Type(isQuick ? ")" : "a");
            var root = editor.Document.Root;
            var text = new TextOfNode(root);
            var length = text.Length;
            app.Type("a");
            Assert.AreEqual(length, text.Length);
            Assert.AreEqual(length + 1, editor.Document.Length);
        }

        app.WaitUntil(() => editor.Colors.IsDone);
    }

    [TestMethod]
    public void AnEditorThatComesBack_GoesOnWithItsColors()
    {
        var editor = new CodeEditor(new TextDocument("#a\nb")) { Colorizer = new CommentColorizer(isQuick: false) };
        var place = new VStack(editor);
        using var app = DocumentEditorTests.Start(place);
        place.Remove(editor);
        app.Turn();
        place.Add(editor);
        app.WaitUntil(() => editor.Colors.IsDone && editor.Lines.Shown.Length == 2);
        Assert.AreEqual("0+2|", Describe(editor));
    }

    /// <summary>Code can be read on the plate, on a selection and on a match.</summary>
    [TestMethod]
    public void EachKind_CanBeReadOnEachGround()
    {
        var failures = new List<string>();
        foreach (var theme in new[] { Theme.Aubade, Theme.Nocturne, Theme.Marcato })
        {
            var plate = theme[ThemeColor.Plate];
            foreach (var kind in Enum.GetValues<TextColorKind>())
            {
                var ink = TimbreEditorPart.Default.GetTextColor(kind) is { IsInherited: false } color ? theme[color] : theme[ThemeColor.Ink];
                foreach (var (name, ground) in new[] { ("the plate", plate), ("a selection", TimbreEditorPart.GetSelectionColor(theme, isUsed: true)), ("a quiet selection", TimbreEditorPart.GetSelectionColor(theme, isUsed: false)), ("a match", theme[ThemeColor.CautionSoft]), ("the line where a program stands", TimbreEditorPart.GetActiveLineColor(theme)) })
                {
                    var contrast = ThemeColors.GetContrast(ink, ContrastTests.Over(ground, plate));
                    if (contrast < 4.5)
                    {
                        failures.Add(string.Create(CultureInfo.InvariantCulture, $"{kind} on {name} in {theme.Name}: {contrast:0.000}"));
                    }
                }
            }
        }

        Assert.IsEmpty(failures, string.Join('\n', failures));
    }

    [TestMethod]
    [DoNotParallelize]
    [DataRow(true)]
    [DataRow(false)]
    public void WhenAllColorsAreThere_NoJobBegins(bool isQuick)
    {
        var editor = new CodeEditor(new TextDocument("one # two\nthree")) { Colorizer = new CommentColorizer(isQuick) };
        using var app = DocumentEditorTests.Start(editor);
        app.WaitUntil(() => editor.Colors.IsDone);
        app.FinishMotion();
        Update();
        Assert.AreEqual(0, app.Allocations(Update));
        Assert.IsTrue(editor.Colors.IsDone);

        void Update()
        {
            editor.Colors.Update();
            editor.Colors.Start(app.Application);
        }
    }

    [TestMethod]
    public void AnotherWidth_AsksOnlyForTheLinesInView()
    {
        var colorizer = new CommentColorizer(isQuick: true);
        var editor = new CodeEditor(new TextDocument(string.Concat(Enumerable.Repeat("some words # and some more words behind them (that belong together)\n", 3_000)))) { Colorizer = colorizer, WrapsLines = true, Width = 400 };
        using var app = DocumentEditorTests.Start(editor);
        app.Run(() => editor.GoTo(3_000));
        app.WaitUntil(() => editor.Colors.IsDone);
        app.FinishMotion();
        var (calls, height) = (colorizer.CallCount, editor.Lines.Height);
        app.Run(() => editor.Width = 200);
        app.FinishMotion();
        Assert.IsGreaterThan(height, editor.Lines.Height);
        Assert.IsTrue(editor.Colors.IsDone);
        Assert.IsLessThan(calls + 50, colorizer.CallCount, "What is known of the lines above does not depend on their rows.");
    }

    [TestMethod]
    [DoNotParallelize]
    public void Typing_NeedsNoMemoryForColors()
    {
        var document = new TextDocument(string.Concat(Enumerable.Repeat("a # line of text\n", 5_000)));
        var editor = new CodeEditor(document) { Colorizer = new CommentColorizer(isQuick: true) };
        using var app = DocumentEditorTests.Start(editor);
        app.WaitUntil(() => editor.Colors.IsDone);
        var colors = editor.Colors;
        Turn();
        Assert.AreEqual(0, app.Allocations(Turn));

        void Turn()
        {
            for (var i = 0; i < 20; i++)
            {
                // The text is the same, so only the work for the colors is seen.
                colors.Apply(document.Root, [new TextChange(0, 1, 1, i, 1, 1)]);
                colors.Update();
                colors.Start(app.Application);
            }
        }
    }

    private static string Describe(CodeEditor editor)
        => string.Join('|', editor.Lines.Shown.ToArray().Select(static line => string.Join(',', line.Colors.Spans.Select(static span => FormattableString.Invariant($"{span.Start}+{span.Length}")))));

    /// <summary>All after a <c>#</c> is a comment, and so is all between brackets, also over lines.</summary>
    private sealed class CommentColorizer(bool isQuick) : ITextColorizer
    {
        private readonly ManualResetEventSlim _gate = new(initialState: true);
        private int _running;
        private int _calls;

        public bool IsQuick => isQuick;

        public int CallCount => Volatile.Read(ref _calls);

        public int MostAtOnce { get; private set; }

        public IDisposable Hold()
        {
            _gate.Reset();
            return new Released(_gate);
        }

        public TextColorState ColorLine(ReadOnlySpan<char> line, TextColorState previous, TextColorSpans colors)
        {
            var state = previous.Value;
            Interlocked.Increment(ref _calls);
            MostAtOnce = Math.Max(MostAtOnce, Interlocked.Increment(ref _running));
            _gate.Wait();
            var place = 0;
            while (place < line.Length)
            {
                var start = state == 1 ? place : line[place..].IndexOfAny('#', '(') is >= 0 and var index ? place + index : line.Length;
                if (start == line.Length)
                {
                    break;
                }

                var end = state == 0 && line[start] == '#' ? line.Length : line[start..].IndexOf(')') is >= 0 and var last ? start + last + 1 : -1;
                state = end < 0 ? 1 : 0;
                place = end < 0 ? line.Length : end;
                colors.Add(start, place - start, TextColorKind.Comment);
            }

            Interlocked.Decrement(ref _running);
            return new TextColorState(state);
        }

        private sealed class Released(ManualResetEventSlim gate) : IDisposable
        {
            public void Dispose() => gate.Set();
        }
    }

    /// <summary>It has an ink for each of two grounds, and knows neither.</summary>
    private sealed class PaletteColorizer : ITextColorizer
    {
        public bool IsQuick => true;

        public TextColorState ColorLine(ReadOnlySpan<char> line, TextColorState state, TextColorSpans colors)
        {
            colors.Add(new TextColorSpan(0, line.Length, TextColorKind.String) { Color = ThemeColor.Parse(line is "dark" ? "#101018" : "#F4F4F0") });
            return state;
        }
    }

    private sealed class FailingColorizer(bool isQuick) : ITextColorizer
    {
        public bool IsQuick => isQuick;

        public TextColorState ColorLine(ReadOnlySpan<char> line, TextColorState state, TextColorSpans colors) => line.Contains('!') ? throw new InvalidOperationException("It knows no such sign.") : state;
    }
}
