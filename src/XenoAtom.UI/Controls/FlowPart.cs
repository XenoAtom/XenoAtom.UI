// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;
using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;

namespace XenoAtom.UI.Controls;

/// <summary>A part of a <see cref="DocumentFlow"/>: a <see cref="TextPart"/>, a <see cref="CodePart"/> or a <see cref="VisualPart"/>.</summary>
/// <remarks>
/// It is data and no visual: the flow makes a visual while the part can be seen. A property that the app changes is seen in the next frame. A part belongs to one place in one flow.
/// </remarks>
public abstract partial class FlowPart : ISelectableText
{
    private SelectedText? _selection;

    private protected FlowPart()
    {
    }

    /// <summary>Gets or sets how many steps it stands to the right, such as an item of a list in another item. From right to left it is to the left.</summary>
    [Bindable]
    public partial int Indent { get; set; }

    /// <summary>Gets or sets the room above it. By default <see cref="double.NaN"/>: the renderer gives each kind of part its own, such as more to a heading.</summary>
    [Bindable, DefaultValue(double.NaN)]
    public partial double SpaceAbove { get; set; } = double.NaN;

    /// <summary>Gets or sets the flow in which it was used last. The app can keep a part without its flow, so it does not keep it in memory.</summary>
    internal WeakReference<DocumentFlow>? Flow { get; set; }

    /// <summary>Gets or sets where it is in the flow. The flow has just written it when it uses it.</summary>
    internal int Index { get; set; }

    /// <summary>Gets or sets the row that shows it now.</summary>
    internal FlowRow? Row { get; set; }

    /// <summary>Gets what is selected in it, or <see langword="null"/> when nobody has done so.</summary>
    internal SelectedText? Selection => _selection;

    /// <inheritdoc/>
    TextLines? ISelectableText.Shown => Row?.TextPart?.Shown;

    /// <inheritdoc/>
    ReadOnlySpan<char> ISelectableText.Text => Row?.TextPart?.Shown is { } lines ? lines.Text : WholeText;

    /// <inheritdoc/>
    int ISelectableText.Length => IsWhole ? 1 : ((ISelectableText)this).Text.Length;

    /// <inheritdoc/>
    bool ISelectableText.IsWhole => IsWhole;

    /// <inheritdoc/>
    string? ISelectableText.Marker => CopiedMarker;

    /// <inheritdoc/>
    SelectedText? ISelectableText.Selection
    {
        get => _selection;
        set
        {
            _selection = value;
            Row?.ShowSelection(value);
        }
    }

    /// <inheritdoc/>
    Visual ISelectableText.Host => OwnHost ?? Rows;

    /// <inheritdoc/>
    bool ISelectableText.HasHost => OwnHost is not null;

    /// <inheritdoc/>
    RectF64 ISelectableText.Place
        => OwnHost is { } host ? RectF64.FromSize(0, 0, host.Bind.Size.Peek().Width, host.Bind.Size.Peek().Height) : Rows.GetBounds(Index);

    private Visual? OwnHost => (Visual?)Row?.TextPart ?? Row?.ContentPart;

    // The flow asks for it, so it is alive.
    private ItemRows Rows => Flow!.TryGetTarget(out var flow) ? flow.Rows : throw new InvalidOperationException("The flow of the part has gone.");

    /// <summary>Gets whether the user can only select all of it.</summary>
    private protected virtual bool IsWhole => false;

    /// <summary>Gets what is copied before the text.</summary>
    private protected virtual string? CopiedMarker => null;

    /// <summary>Gets what is copied of it.</summary>
    private protected abstract string WholeText { get; }

    /// <summary>Lets a row show the part. It is called again when something changes that it has read.</summary>
    internal abstract void Fill(FlowRow row);

    /// <inheritdoc/>
    double ISelectableText.GetLeft(TextLines lines) => Row?.TextPart?.GetLeft(lines) ?? 0;
}
