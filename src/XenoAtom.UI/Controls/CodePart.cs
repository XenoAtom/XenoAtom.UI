// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>Some lines of code in a <see cref="DocumentFlow"/>, on a plate of their own with a button that copies them.</summary>
/// <remarks>
/// It has a visual for all of its lines together. A file of thousands of lines belongs in a <see cref="CodeEditor"/>, in a <see cref="VisualPart"/> and with a height.
/// </remarks>
/// <example>
/// <code>
/// new CodePart("dotnet add package XenoAtom.UI") { Title = "Shell" }
/// </code>
/// </example>
public sealed partial class CodePart : FlowPart
{
    // The kinds of the runs are only there when the colorizer has a palette of its own. Then the theme decides what can be read.
    private (string? Code, ITextColorizer? Colorizer, IReadOnlyList<ParagraphRun> Runs, List<TextColorKind>? Kinds) _colored = (null, null, [], null);
    private (Theme? Theme, IReadOnlyList<ParagraphRun> Runs) _readable = (null, []);

    /// <summary>Initializes a new instance of the <see cref="CodePart"/> class.</summary>
    /// <param name="code">The lines, with <c>\n</c> between them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="code"/> is <see langword="null"/>.</exception>
    public CodePart(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        Code = code;
    }

    /// <summary>Gets or sets the lines, with <c>\n</c> between them.</summary>
    [Bindable]
    public partial string? Code { get; set; }

    /// <summary>Gets or sets what stands above it, such as the name of a language or of a file, or <see langword="null"/>.</summary>
    [Bindable]
    public partial string? Title { get; set; }

    /// <summary>Gets or sets what finds the colors, or <see langword="null"/>. It is asked on the UI thread, once for each text.</summary>
    [Bindable]
    public partial ITextColorizer? Colorizer { get; set; }

    /// <summary>Gets or sets whether a long line goes on in the next one. By default all lines scroll to the side together.</summary>
    [Bindable]
    public partial bool WrapsLines { get; set; }

    /// <inheritdoc/>
    private protected override string WholeText => Bind.Code.Peek() ?? "";

    /// <inheritdoc/>
    public override string ToString() => $"{nameof(CodePart)} \"{Bind.Title.Peek() ?? WholeText}\"";

    /// <inheritdoc/>
    internal override void Fill(FlowRow row) => row.ShowCode(this);

    /// <summary>Gets the code with its colors. It is the same list as long as nothing changes.</summary>
    /// <param name="theme">The theme of the row that shows it.</param>
    internal IReadOnlyList<ParagraphRun> GetRuns(Theme theme)
    {
        var (code, colorizer) = (Code ?? "", Colorizer);
        if (_colored.Code != code || !ReferenceEquals(_colored.Colorizer, colorizer))
        {
            var (made, found) = colorizer is null ? ([new ParagraphRun(code)], null) : GetColored(code, colorizer);
            _colored = (code, colorizer, made, found);
            _readable = (null, []);
        }

        var (runs, kinds) = (_colored.Runs, _colored.Kinds);
        if (kinds is null)
        {
            return runs;
        }

        if (!ReferenceEquals(_readable.Theme, theme))
        {
            _readable = (theme, [.. runs.Select((run, index) => run with { Color = CodeInks.Get(run.Color, CodeInks.Get(kinds[index]), theme, ThemeColor.Well) })]);
        }

        return _readable.Runs;
    }

    private static (List<ParagraphRun> Runs, List<TextColorKind>? Kinds) GetColored(string code, ITextColorizer colorizer)
    {
        var (runs, kinds, hasOwn) = (new List<ParagraphRun>(), new List<TextColorKind>(), false);
        var spans = new List<TextColorSpan>();
        var (state, done, start) = (default(TextColorState), 0, 0);
        while (true)
        {
            var length = code.AsSpan(start).IndexOf('\n');
            var end = length < 0 ? code.Length : start + length;
            spans.Clear();
            state = colorizer.ColorLine(code.AsSpan(start, end - start), state, new TextColorSpans(spans));
            foreach (var span in spans)
            {
                var ink = span.Color.IsInherited ? CodeInks.Get(span.Kind) : span.Color;
                if (!ink.IsInherited || span.Weight != 0 || span.Decorations != 0)
                {
                    hasOwn |= !span.Color.IsInherited;
                    Add(start + span.Start, default);
                    Add(start + span.End, ink, span);
                }
            }

            if (length < 0)
            {
                Add(code.Length, default);
                return (runs, hasOwn ? kinds : null);
            }

            start = end + 1;
        }

        // All up to a place that has no run yet. A colorizer of the app can be wrong about the end of the text.
        void Add(int end, ThemeColor color, TextColorSpan span = default)
        {
            end = Math.Min(end, code.Length);
            if (end > done)
            {
                runs.Add(new ParagraphRun(code[done..end])
                {
                    Color = color,
                    IsStrong = span.Weight >= 650,
                    IsEmphasized = span.Weight is > 0 and < 650,
                    IsStruck = (span.Decorations & TextDecorations.Strikethrough) != 0,
                });
                kinds.Add(span.Kind);
                done = end;
            }
        }
    }
}
