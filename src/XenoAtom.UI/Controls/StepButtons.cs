// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Two arrows at the end of a number, one above the other. They are seen while somebody is at the field, and their room is always there, so that the number does not move.</summary>
/// <remarks>They are no buttons for a screen reader: the field itself becomes larger and smaller.</remarks>
internal sealed partial class StepButtons : Visual
{
    private readonly IStepped _field;
    private readonly HoldRepeat _repeat;

    // The arrow that is held: 1 for the upper one, -1 for the lower one, or 0.
    private int _held;
    private bool _isAway;

    public StepButtons(IStepped field)
    {
        _field = field;
        _repeat = new HoldRepeat(this, () =>
        {
            // A pointer that has left the arrow can come back.
            if (!_isAway)
            {
                _field.Step(_held);
            }
        });
        Cursor = CursorShape.Default;

        // The arrows are narrower than their icons.
        Margin = new InsetsF64(0, 0, -4, 0);
    }

    /// <summary>Gets the arrow under the pointer, as <see cref="_held"/>.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    private partial int Over { get; set; }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left)
        {
            return;
        }

        e.IsHandled = true;
        (_held, _isAway) = (GetArrow(e), false);
        Over = _held;
        _repeat.Start();
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        Over = GetArrow(e);
        if (_held != 0)
        {
            _isAway = !e.IsInside || Over != _held;
            e.IsHandled = true;
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left && _held != 0)
        {
            e.IsHandled = true;
            End();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled() => End();

    /// <inheritdoc/>
    protected override void OnDetached() => End();

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        // As high as the field, because a pointer has to hit them.
        return new SizeHints(new SizeF64(GetSide(context.Sizes), context.Sizes.Control));
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        if (!_field.IsAtHand)
        {
            return;
        }

        var side = GetSide(context.Theme.Sizes);
        var middle = context.Bounds.Center.Y;
        Draw(context, Icons.ChevronUp, 1, middle - side + .5);
        Draw(context, Icons.ChevronDown, -1, middle - .5);

        void Draw(DrawContext context, IconData icon, int way, double top)
            => context.Icon(icon, RectF64.FromSize(0, top, side, side), !_field.CanStep(way) ? ThemeColor.InkOff : IsHovered && Over == way ? ThemeColor.Ink : ThemeColor.InkSoft);
    }

    private static double GetSide(ThemeSizes sizes) => sizes.SmallIcon - 2;

    private int GetArrow(in PointerEvent e) => e.GetPosition(this).Y < Bind.Size.Peek().Height / 2 ? 1 : -1;

    private void End()
    {
        if (_held != 0)
        {
            _held = 0;
            _repeat.Stop();
            _field.EndSteps();
        }
    }
}

/// <summary>What <see cref="StepButtons"/> change.</summary>
internal interface IStepped
{
    /// <summary>Gets whether somebody is at the field, with the pointer or with the keyboard.</summary>
    bool IsAtHand { get; }

    /// <summary>Gets whether the number can become larger, or smaller for -1.</summary>
    bool CanStep(int way);

    /// <summary>Makes the number larger or smaller by some steps, as an act of a person.</summary>
    void Step(int steps);

    /// <summary>Tells the app that this change has ended.</summary>
    void EndSteps();
}
