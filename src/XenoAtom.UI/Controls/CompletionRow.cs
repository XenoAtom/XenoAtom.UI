// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A row in the list of an editor with what can stand at the caret, see <see cref="DocumentEditor.Completer"/>.</summary>
public sealed class CompletionRow : ItemRow
{
    private readonly CompletionList _list;
    private readonly CompletionPart _part;
    private readonly State<int> _item;

    internal CompletionRow(CompletionList list, CompletionPart part, State<int> item) : base(list)
    {
        (_list, _part, _item) = (list, part, item);
        Picture = new Icon { IsVisible = part.HasPictures }.Data(() => Item is { } shown ? shown.Icon ?? CompletionLook.GetIcon(shown.Kind) : null).Color(() => IsCurrent || Item is not { } shown ? default : shown.IconColor.IsInherited ? CompletionLook.GetColor(shown.Kind) : shown.IconColor);
        Label = new TextBlock(() => Item?.Text) { Kind = TextKind.Code, MaxLines = 1, Trimming = TextTrimming.End }.Spans(GetFoundLetters);
        Detail = new TextBlock(() => Item?.Detail) { Kind = TextKind.Caption, MaxLines = 1, Trimming = TextTrimming.End }.Color(() => IsCurrent ? default : ThemeColor.InkFaint);
        SetContent(new HStack(Picture, Label.Grow(1), Detail) { Spacing = 8 });
    }

    /// <summary>Gets what somebody can choose here.</summary>
    public TextCompletion? Item => _item.Value is var index && index < _part.All.Count ? _part.All[index] : null; // The list can have become shorter, and the row goes a moment later.

    /// <summary>Gets the visual with the picture.</summary>
    internal Icon Picture { get; }

    /// <summary>Gets the visual with the text.</summary>
    internal TextBlock Label { get; }

    /// <summary>Gets the visual with the short text at the end.</summary>
    internal TextBlock Detail { get; }

    /// <summary>Gets all that the row shows. A renderer gives it its place and draws it.</summary>
    public Visual Body => Content!;

    /// <summary>Marks the letters that somebody has typed.</summary>
    private IReadOnlyList<TextSpan>? GetFoundLetters()
        => _part.FindLetters(_item.Value) is { Length: > 0 } letters ? [new TextSpan(letters.Start, letters.Length) { Weight = 700, Color = IsCurrent ? default : ThemeColor.AccentInk }] : null;

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetCompletionRow(this);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        e.IsHandled = true;
        if (e.Button == PointerButton.Left)
        {
            _list.GoTo(this);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        e.IsHandled = true;
        if (e is { Button: PointerButton.Left, IsInside: true })
        {
            _part.Take(_item.Peek());
        }
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Name = Item?.Text;
        semantics.Help = Item?.Detail;
        semantics.Actions = (semantics.Actions & ~SemanticActions.Press) | SemanticActions.Select;
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request) => request.Action == SemanticActions.Select ? _part.Take(_item.Peek()) : base.OnAction(request);
}
