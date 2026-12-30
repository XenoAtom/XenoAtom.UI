// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The bar below a <see cref="LogView"/> that says how many new lines there are. A press goes to the newest one. The view makes it, and <see cref="Skin.GetLogBar"/> draws it.</summary>
public sealed class LogBar : Pressable
{
    private readonly LogView _view;

    internal LogBar(LogView view)
    {
        _view = view;
        Cursor = CursorShape.Hand;
        AddChild(Label = new TextBlock(() => LogRow.FormatWords(UIStrings.Of(this).GetNewLines(view.NewLineCount), view.NewLineCount)) { Wrapping = Drawing.Text.TextWrapping.NoWrap });
        AddChild(Hint = new TextBlock(() => UIStrings.Of(this).ToTheEnd) { Wrapping = Drawing.Text.TextWrapping.NoWrap });
        AddChild(KeyLabel = new TextBlock(() => UIStrings.Of(this).GetKeyName("End")) { Wrapping = Drawing.Text.TextWrapping.NoWrap });
    }

    /// <summary>Gets the number of new lines, in words.</summary>
    public Visual Label { get; }

    /// <summary>Gets what a press does, in words.</summary>
    public Visual Hint { get; }

    /// <summary>Gets the name of the key that does the same.</summary>
    public Visual KeyLabel { get; }

    /// <inheritdoc/>
    /// <remarks>The log has the keyboard, and the key does the same.</remarks>
    protected internal override bool IsFocusable => false;

    /// <inheritdoc/>
    protected override void OnPress() => _view.GoToEnd();

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetLogBar(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        (semantics.Role, semantics.Actions) = (Role.Button, semantics.Actions | SemanticActions.Press);
        semantics.LabeledBy = Label;
        semantics.Help = UIStrings.Of(this).ToTheEnd;
    }
}
