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
        Assert.IsLessThanOrEqualTo(1, colorizer.MostAtOnce);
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
            editor.Colors.Update(app.Application);
            editor.Colors.Start(app.Application);
        }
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
                colors.Update(app.Application);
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

        public int ColorLine(ReadOnlySpan<char> line, int state, TextColorSpans colors)
        {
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
            return state;
        }

        private sealed class Released(ManualResetEventSlim gate) : IDisposable
        {
            public void Dispose() => gate.Set();
        }
    }

    private sealed class FailingColorizer(bool isQuick) : ITextColorizer
    {
        public bool IsQuick => isQuick;

        public int ColorLine(ReadOnlySpan<char> line, int state, TextColorSpans colors) => line.Contains('!') ? throw new InvalidOperationException("It knows no such sign.") : state;
    }
}
