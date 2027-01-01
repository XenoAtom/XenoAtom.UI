// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The common title of columns beside each other that have the same <see cref="DataGridColumn.Group"/>. The grid makes it, above the titles of these columns.</summary>
public sealed partial class DataGridGroupTitle : Control
{
    internal DataGridGroupTitle()
        => SetOnlyChild(new TextBlock { Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.End }.Text(() => Text));

    /// <summary>Gets the text, which is the <see cref="DataGridColumn.Group"/>.</summary>
    [Bindable]
    public partial string Text { get; internal set; } = "";

    /// <summary>Gets what shows the text.</summary>
    public Visual Label => GetOnlyChild()!;

    /// <summary>Gets or sets where its first column begins, and where the last one ends, from the start of all columns.</summary>
    [Bindable]
    internal partial (double Left, double Right) Place { get; set; }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetDataGridGroupTitle(this);
    }

    /// <inheritdoc/>
    /// <remarks>Its text says all.</remarks>
    protected internal override void Describe(ref Semantics semantics)
    {
    }
}
