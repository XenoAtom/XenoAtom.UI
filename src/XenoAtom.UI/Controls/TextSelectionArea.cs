// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Lets the user select over several texts, such as the paragraphs of an article, and copy them.</summary>
/// <remarks>
/// <code>
/// new TextSelectionArea(new VStack(title, new Paragraph("What is new"), new Paragraph("How to begin")))
/// </code>
/// It selects in each <see cref="Paragraph"/> and each <see cref="TextBlock"/> in it, however deep, from any place to any other. What uses the pointer itself keeps it, such as a button, a field, a
/// list, a text with <see cref="TextBlock.IsSelectable"/> or another area, and its words are not selected. <see cref="TextSelectionFluent"/> leaves out other parts, such as line numbers.
/// <para>
/// The copy has the texts in the order in which they are read, with a tab between those in one row of a <see cref="Grid"/> and a new line between all others. The area is one stop for Tab, and Shift
/// with the arrows selects from the first text in the view, or from where the pointer was.
/// </para>
/// </remarks>
public sealed partial class TextSelectionArea : Control, ITextRegion
{
    /// <summary>Initializes a new instance of the <see cref="TextSelectionArea"/> class.</summary>
    public TextSelectionArea()
    {
        Selector = new TextSelector(this, this);
        Selector.Listen();
    }

    /// <summary>Initializes a new instance of the <see cref="TextSelectionArea"/> class.</summary>
    /// <param name="content">What has the texts.</param>
    public TextSelectionArea(Visual? content) : this() => Content = content;

    /// <summary>Gets or sets what has the texts.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get => GetOnlyChild();
        set => SetOnlyChild(value);
    }

    /// <summary>Gets what selects in it.</summary>
    internal TextSelector Selector { get; }

    /// <inheritdoc/>
    internal override bool UsesDrag => true;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    internal override TextSelector? TextSelector => Selector;

    /// <summary>Gets the text that is selected, as it is copied, or an empty one.</summary>
    /// <returns>The text.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public string GetSelectedText()
    {
        VerifyAccess();
        using var untracked = Run.Untracked();
        return Selector.GetText();
    }

    /// <summary>Selects all texts. They are only copied by the keys of the user while the area has the keyboard.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void SelectAllText()
    {
        VerifyAccess();
        using var untracked = Run.Untracked();
        Selector.SelectAll();
    }

    /// <summary>Selects nothing any more.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ClearSelection()
    {
        VerifyAccess();
        using var untracked = Run.Untracked();
        Selector.Clear();
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetTextSelectionArea(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.States) = (Role.Document, semantics.States | SemanticStates.ReadOnly);

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e) => Selector.Press(ref e);

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e) => Selector.Move(ref e);

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e) => Selector.Release(ref e);

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled() => Selector.Cancel();

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        // A field in the area has its own selection.
        if (IsFocused)
        {
            Selector.KeyDown(ref e);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnFocusLost() => Selector.LoseFocus();

    /// <inheritdoc/>
    protected override void OnDetached() => Selector.End();

    /// <inheritdoc/>
    internal override CursorShape? FindCursor(Visual hovered, PointF64 position)
    {
        if (Selector.IsDragging)
        {
            return CursorShape.Text;
        }

        var origin = GetPositionInWindow();
        return IsEffectivelyEnabled && TakesPointerOf(hovered) && AreaTexts.HasTextAt(this, new PointF64(position.X - origin.X, position.Y - origin.Y)) ? CursorShape.Text : null;
    }

    /// <inheritdoc/>
    void ITextRegion.AddTexts(TextOrder order) => AreaTexts.Add(this, order);

    /// <inheritdoc/>
    bool ITextRegion.TakesPointerOf(Visual visual) => TakesPointerOf(visual);

    private bool TakesPointerOf(Visual visual)
    {
        for (var inner = visual; inner is not null && !ReferenceEquals(inner, this); inner = inner.PlaceParent)
        {
            // A link gives a press back when the pointer moves on.
            if (inner is not ParagraphLink && AreaTexts.KeepsPointer(inner))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    protected internal override void OnFocusGot() => Selector.GetFocus();
}
