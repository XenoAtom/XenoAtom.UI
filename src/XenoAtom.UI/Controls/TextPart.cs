// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A text in a <see cref="DocumentFlow"/>: a paragraph, a heading, an item of a list, a quote.</summary>
/// <example>
/// <code>
/// new TextPart("What is new") { Kind = TextKind.Heading };
/// new TextPart("Version 2 opens ", new ParagraphRun("large files") { IsStrong = true }, ".");
/// new TextPart("Search in all files") { Marker = "•" };
/// </code>
/// </example>
public sealed partial class TextPart : FlowPart
{
    // The text of all runs, for somebody who selects it while nobody sees it.
    private (IReadOnlyList<ParagraphRun>? Runs, string Text) _whole = (null, "");

    /// <summary>Initializes a new instance of the <see cref="TextPart"/> class.</summary>
    public TextPart()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TextPart"/> class.</summary>
    /// <param name="runs">The parts of the text. A string is one of them.</param>
    /// <exception cref="ArgumentException">One of them is <see langword="null"/>.</exception>
    public TextPart(params ReadOnlySpan<ParagraphRun> runs)
    {
        foreach (var run in runs)
        {
            if (run is null)
            {
                throw new ArgumentException("A run is null.", nameof(runs));
            }
        }

        Runs = runs.ToArray();
    }

    /// <summary>Gets or sets the text. Set another list for a change: nobody sees one in the list.</summary>
    [Bindable]
    public partial IReadOnlyList<ParagraphRun>? Runs { get; set; }

    /// <summary>Gets or sets what the text is for. By default it is a text to read. The kinds from <see cref="TextKind.Display"/> to <see cref="TextKind.Subheading"/> are headings for a screen reader too.</summary>
    [Bindable]
    public partial TextKind Kind { get; set; }

    /// <summary>Gets or sets the color of what has none of its own. By default it is the one of the text.</summary>
    [Bindable]
    public partial ThemeColor Color { get; set; }

    /// <summary>Gets or sets what stands before the text of an item of a list, such as <c>•</c> or <c>1.</c>, or <see langword="null"/>. All lines of the text begin behind it, and a copy has it too.</summary>
    [Bindable]
    public partial string? Marker { get; set; }

    /// <summary>Gets or sets whether somebody else has said it. It has a line at its side.</summary>
    [Bindable]
    public partial bool IsQuote { get; set; }

    /// <summary>Gets whether it is a heading.</summary>
    internal bool IsHeading => Kind is >= TextKind.Display and <= TextKind.Subheading;

    /// <inheritdoc/>
    private protected override string? CopiedMarker => Bind.Marker.Peek();

    /// <inheritdoc/>
    private protected override string WholeText
    {
        get
        {
            var runs = Bind.Runs.Peek();
            if (!ReferenceEquals(runs, _whole.Runs))
            {
                _whole = (runs, runs is null ? "" : runs.Count == 1 ? runs[0].Text : string.Concat(runs.Select(static run => run.Text)));
            }

            return _whole.Text;
        }
    }

    /// <inheritdoc/>
    public override string ToString() => $"{nameof(TextPart)} \"{WholeText}\"";

    /// <inheritdoc/>
    internal override void Fill(FlowRow row) => row.ShowText(this);
}
