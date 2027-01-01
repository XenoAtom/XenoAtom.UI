// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The place of a part in a <see cref="DocumentFlow"/>. The flow makes it, and <see cref="Skin.GetFlowRow"/> draws it.</summary>
/// <remarks>The visuals of a text and of code stay in the row, and show the next part that comes into it.</remarks>
public sealed partial class FlowRow : ItemRow
{
    private readonly State<FlowPart> _item;
    private FillRun? _fill;

    private Paragraph? _text;
    private Paragraph? _code;
    private ScrollViewer? _codeView;
    private TextBlock? _marker;
    private TextBlock? _title;
    private Button? _copy;

    // What a visual part has given, and which one.
    private (VisualPart Part, Visual Visual)? _given;

    internal FlowRow(DocumentFlow flow, State<FlowPart> item) : base(flow)
    {
        Flow = flow;
        _item = item;
    }

    /// <summary>Gets the flow.</summary>
    public DocumentFlow Flow { get; }

    /// <summary>Gets the part that the row shows, or <see langword="null"/> while it waits for one.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial FlowPart? Part { get; private set; }

    /// <summary>Gets what shows the part. A renderer gives it its place.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial Visual? ContentPart { get; private set; }

    /// <summary>Gets what stands before the first line of a text, or <see langword="null"/>.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial Visual? MarkerPart { get; private set; }

    /// <summary>Gets the title of some code, or <see langword="null"/>.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial Visual? TitlePart { get; private set; }

    /// <summary>Gets the button that copies some code, or <see langword="null"/>.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial Visual? CopyPart { get; private set; }

    /// <summary>Gets where the plate below some code is, or the text of a quote. A renderer has written it with <see cref="PlaceGround"/>.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial RectF64 Ground { get; private set; }

    /// <summary>Gets the part above it, or <see langword="null"/> for the first one. It says how much room a renderer leaves between them.</summary>
    public FlowPart? PartAbove => Index is > 0 and var index && index <= Flow.ItemCount ? Flow.GetItem(index - 1) : null;

    /// <summary>Gets the color over a visual that is selected, or <see cref="ThemeColor.Inherited"/>. A text draws its selection itself.</summary>
    public ThemeColor SelectionColor => WholeSelection is { HasRange: true } selection ? selection.Color : ThemeColor.Inherited;

    /// <summary>Gets the visual with the letters of the part.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    internal partial Paragraph? TextPart { get; private set; }

    [Bindable(Kind = PropertyKind.Picture, IsCorrected = true)]
    private partial SelectedText? WholeSelection { get; set; }

    /// <summary>For the arrange of a renderer: says where the ground of the part is, from left to right in each language.</summary>
    /// <param name="place">The place in the row.</param>
    public void PlaceGround(RectF64 place) => Ground = place;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetFlowRow(this);
    }

    /// <inheritdoc/>
    /// <remarks>A reader reads the page, and not a list: the parts are there without a place between them.</remarks>
    protected internal override void Describe(ref Semantics semantics)
    {
    }

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        base.OnAttached();
        _fill = new FillRun(this);
        SystemWindow!.Queue.Enqueue(_fill);
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _fill?.Dispose();
        _fill = null;
        Forget(Bind.Part.Peek());
        base.OnDetached();
    }

    /// <inheritdoc/>
    internal override void OnScopeChanged() => _fill?.Invalidate();

    /// <summary>The selection of the part is another object from now on.</summary>
    internal void ShowSelection(SelectedText? selection)
    {
        if (Bind.TextPart.Peek() is { } text)
        {
            text.Selection = selection;
        }

        WholeSelection = Bind.Part.Peek() is VisualPart ? selection : null;
    }

    internal void ShowText(TextPart part)
    {
        var (runs, kind, color, marker, role) = (part.Runs, part.Kind, part.Color, part.Marker, part.IsHeading ? Role.Heading : Role.None);
        using var untracked = Run.Untracked();
        var text = _text ??= Add(new Paragraph());
        (text.Runs, text.Kind, text.Color, text.ReadAs) = (runs, kind, color, role);
        if (marker is { Length: > 0 })
        {
            var visual = _marker ??= Add(new TextBlock());
            (visual.Text, visual.Kind) = (marker, kind);
        }

        Show(text, text, marker is { Length: > 0 } ? _marker : null, null, null);
    }

    internal void ShowCode(CodePart part)
    {
        var (runs, title, wraps) = (part.GetRuns(Scope!.Theme), part.Title, part.WrapsLines);
        using var untracked = Run.Untracked();
        if (_codeView is null)
        {
            _code = new Paragraph { Kind = TextKind.Code, ReadAs = Role.Code };

            // Code is the same in each language.
            _codeView = Add(new ScrollViewer(_code) { Directions = ScrollDirections.Horizontal, FlowDirection = XenoAtom.UI.FlowDirection.LeftToRight });
            _copy = Add(new Button(new Icon(Icons.Copy)) { Kind = ButtonKind.Quiet, IsTool = true }
                .Name(() => UIStrings.Of(this).Copy)
                .Tooltip(() => UIStrings.Of(this).Copy)
                .OnClicked(_ => Copy()));
        }

        (_code!.Runs, _code.Wrapping) = (runs, wraps ? default : TextWrapping.NoWrap);
        _codeView.Directions = wraps ? ScrollDirections.None : ScrollDirections.Horizontal;
        if (title is { Length: > 0 })
        {
            (_title ??= Add(new TextBlock { Kind = TextKind.Caption, Color = ThemeColor.InkSoft }.Trimming(TextTrimming.End))).Text = title;
        }

        Show(_codeView, _code, null, title is { Length: > 0 } ? _title : null, _copy);
    }

    internal void ShowVisual(VisualPart part)
    {
        using var untracked = Run.Untracked();
        if (_given is not var (last, visual) || !ReferenceEquals(last, part))
        {
            visual = part.GetVisual();
            if (visual.Parent is FlowRow row && !ReferenceEquals(row, this) && (row.Bind.Index.Peek() < 0 || row.SystemWindow is null))
            {
                // The part had this row before.
                row.DropGiven();
            }

            Add(visual);
            _given = (part, visual);
        }

        Show(visual, null, null, null, null);
    }

    private void Copy()
    {
        if (Bind.Part.Peek() is CodePart part)
        {
            ClipboardWriter.Write(SystemWindow?.Application?.Clipboard, part.Bind.Code.Peek() ?? "");
        }
    }

    private T Add<T>(T visual)
        where T : Visual
    {
        AddChild(visual);
        return visual;
    }

    private void Show(Visual? content, Paragraph? text, Visual? marker, Visual? title, Visual? copy)
    {
        (ContentPart, TextPart, MarkerPart, TitlePart, CopyPart) = (content, text, marker, title, copy);
        foreach (var child in UntrackedChildren)
        {
            child.IsVisible = ReferenceEquals(child, content) || ReferenceEquals(child, marker) || ReferenceEquals(child, title) || ReferenceEquals(child, copy);
        }
    }

    private void Fill()
    {
        var (part, isUsed) = (_item.Value, Index >= 0);
        var last = Bind.Part.Peek();
        if (!isUsed && SystemWindow!.IsUsing(this))
        {
            // It goes as soon as nobody works in it any more.
            return;
        }

        if (!isUsed || !ReferenceEquals(last, part))
        {
            Forget(last);
            using var untracked = Run.Untracked();
            if (_given is var (given, _) && !(isUsed && ReferenceEquals(given, part)))
            {
                DropGiven();
            }
        }

        if (!isUsed)
        {
            Part = null;
            Show(null, null, null, null, null);
            return;
        }

        (part.Row, part.Flow, Part) = (this, Flow.Weak, part);
        part.Fill(this);
        ShowSelection(part.Selection);
    }

    private void Forget(FlowPart? part)
    {
        if (part is not null && ReferenceEquals(part.Row, this))
        {
            part.Row = null;
        }
    }

    private void DropGiven()
    {
        if (_given is var (_, visual))
        {
            _given = null;
            (ContentPart, Part) = (null, null);
            RemoveChild(visual);
        }
    }

    /// <summary>Gives the row what its part has. It runs again when something of it changes.</summary>
    private sealed class FillRun(FlowRow row) : Run, IVisualRun
    {
        public Visual Visual => row;

        public override int Order => Phase.Build.GetOrder(row.Depth);

        public override string ToString() => $"Part of {row}";

        protected override void Execute()
        {
            try
            {
                row.Fill();
            }
            catch (Exception exception) when (FailedParts.TryShow(row, exception))
            {
            }
        }

        protected override void OnInvalidated(in RunInvalidation invalidation) => row.SystemWindow?.Queue.Enqueue(this, invalidation);
    }
}
