// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The cross at the end of a <see cref="TextField"/> that deletes its text. The keyboard has other ways to do it, and never comes here.</summary>
internal sealed class ClearButton : Visual
{
    // Larger than what is seen, because a pointer has to hit it.
    private const double Side = 16;
    private const double Arm = 3.5;

    private readonly TextField _field;

    public ClearButton(TextField field)
    {
        _field = field;
        Cursor = CursorShape.Default;
        this.IsVisible(() => field.CanClear);
    }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Button;
        semantics.Name = "Clear";
        semantics.Actions |= SemanticActions.Press;
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action != SemanticActions.Press)
        {
            return base.OnAction(request);
        }

        return _field.ClearByUser();
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e) => e.IsHandled = e.Button == PointerButton.Left;

    /// <inheritdoc/>
    protected internal override void OnPointerClicked(ref PointerEvent e)
    {
        _field.ClearByUser();
        e.IsHandled = true;
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(Side, Side));

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        var (recorder, transform, color) = (context.Recorder, context.Transform, context.GetColor(IsHovered ? ThemeColor.Ink : ThemeColor.InkSoft));
        var (x, y, stroke) = (Size.Width / 2, Size.Height / 2, new Stroke(1.4) { Cap = LineCap.Round });
        recorder.StrokeLine(new PointF64(x - Arm, y - Arm), new PointF64(x + Arm, y + Arm), stroke, color, transform);
        recorder.StrokeLine(new PointF64(x + Arm, y - Arm), new PointF64(x - Arm, y + Arm), stroke, color, transform);
    }
}
