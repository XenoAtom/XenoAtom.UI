// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;

namespace XenoAtom.UI.Text;

/// <summary>A link in a text.</summary>
/// <param name="Address">Where it leads.</param>
/// <param name="Range">Its place in the text.</param>
internal readonly record struct LinkRange(Uri Address, TextRange Range);

/// <summary>The text of some <see cref="ParagraphRun"/>s, with the looks of its parts.</summary>
internal sealed class RunText
{
    private const int EmphasizedWeight = 150;
    private const int StrongWeight = 250;
    private const int MaxWeight = 800;

    private readonly IReadOnlyList<ParagraphRun>? _runs;
    private readonly List<LinkRange> _links = [];
    private readonly List<TextRange> _codes = [];
    private TextSpan[]? _spans;
    private int _weight;

    public RunText(IReadOnlyList<ParagraphRun>? runs)
    {
        _runs = runs;
        if (runs is null)
        {
            Text = "";
            return;
        }

        Text = runs.Count == 1 ? runs[0].Text : string.Concat(runs.Select(static run => run.Text));
        var start = 0;
        foreach (var run in runs)
        {
            var range = new TextRange(start, start + run.Text.Length);
            start = range.End;
            if (range.Length == 0)
            {
                continue;
            }

            if (run.Link is { } address)
            {
                if (_links is [.., var last] && ReferenceEquals(last.Address, address) && last.Range.End == range.Start)
                {
                    _links[^1] = last with { Range = new TextRange(last.Range.Start, range.End) };
                }
                else
                {
                    _links.Add(new LinkRange(address, range));
                }
            }

            if (run.IsCode)
            {
                if (_codes is [.., var before] && before.End == range.Start)
                {
                    _codes[^1] = new TextRange(before.Start, range.End);
                }
                else
                {
                    _codes.Add(range);
                }
            }
        }
    }

    public string Text { get; }

    public List<LinkRange> Links => _links;

    /// <summary>Gets the parts that stand on a small plate.</summary>
    public List<TextRange> Codes => _codes;

    /// <summary>Gets whether this is the text of some runs. Nobody sees a change in a list, as with the spans of a text block.</summary>
    public bool IsOf(IReadOnlyList<ParagraphRun>? runs) => ReferenceEquals(runs, _runs);

    /// <summary>Gets the looks of the parts in a text of a weight. It is the same list as long as the weight is the same.</summary>
    public TextSpan[]? GetSpans(int weight)
    {
        if (_runs is null || (_spans is not null && _weight == weight))
        {
            return _spans;
        }

        var spans = new TextSpan[_runs.Count];
        var start = 0;
        for (var i = 0; i < spans.Length; i++)
        {
            var run = _runs[i];
            var more = (run.IsStrong ? StrongWeight : 0) + (run.IsEmphasized ? EmphasizedWeight : 0);
            spans[i] = new TextSpan(start, run.Text.Length)
            {
                Weight = more == 0 ? 0 : Math.Min(MaxWeight, weight + more),
                IsMono = run.IsCode,
                Color = run.Color.IsInherited && run.Link is not null ? ThemeColor.AccentInk : run.Color,
                Decorations = run.Decorations,
            };
            start += run.Text.Length;
        }

        (_spans, _weight) = (spans, weight);
        return spans;
    }
}
