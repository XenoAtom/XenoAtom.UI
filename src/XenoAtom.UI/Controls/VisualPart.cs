// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Any visual in a <see cref="DocumentFlow"/>, such as a picture, a chart, a table or a field.</summary>
/// <remarks>
/// The user selects it whole, and a copy has its <see cref="Text"/>. What uses the pointer itself keeps it, such as a button.
/// </remarks>
/// <example>
/// <code>
/// new VisualPart(() => new Image(source)) { Text = "The new window" }
/// </code>
/// </example>
public sealed partial class VisualPart : FlowPart
{
    private readonly Visual? _visual;
    private readonly Func<Visual>? _create;

    /// <summary>Initializes a new instance of the <see cref="VisualPart"/> class with a visual that is always the same, such as one in which somebody writes.</summary>
    /// <param name="visual">The visual. It leaves the window while nobody can see it, and comes back as it was.</param>
    /// <exception cref="ArgumentNullException"><paramref name="visual"/> is <see langword="null"/>.</exception>
    public VisualPart(Visual visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        _visual = visual;
    }

    /// <summary>Initializes a new instance of the <see cref="VisualPart"/> class with a visual that exists only while somebody can see it.</summary>
    /// <param name="create">Makes the visual, each time that the part comes near the view.</param>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    public VisualPart(Func<Visual> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        _create = create;
    }

    /// <summary>Gets or sets what a copy has for it, such as the words for a picture or the rows of a table, or <see langword="null"/> for nothing.</summary>
    [Bindable]
    public partial string? Text { get; set; }

    /// <inheritdoc/>
    private protected override bool IsWhole => true;

    /// <inheritdoc/>
    private protected override string WholeText => Bind.Text.Peek() ?? "";

    /// <inheritdoc/>
    public override string ToString() => $"{nameof(VisualPart)} \"{WholeText}\"";

    /// <inheritdoc/>
    internal override void Fill(FlowRow row) => row.ShowVisual(this);

    /// <summary>Gets the visual for a row.</summary>
    internal Visual GetVisual() => _visual ?? _create!() ?? throw new InvalidOperationException($"The function of {this} has returned no visual.");
}
