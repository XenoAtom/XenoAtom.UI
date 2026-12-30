// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The hint of a visual: a text, and the keys that do the same.</summary>
internal sealed class Tooltip(Func<string?> getText, KeySequence keys) : ITooltip
{
    private static readonly TimeSpan s_delay = TimeSpan.FromMilliseconds(250);

    // A hint far away from the pointer is for nothing that the user looks at.
    private const double MaxDistance = 80;

    private UITimer? _timer;
    private Visual? _owner;
    private Layer? _layer;

    public string? Text => getText() is { Length: > 0 } text ? text : null;

    public void Enter(Visual owner, bool isAtOnce)
    {
        _owner = owner;
        if (isAtOnce)
        {
            Open();
            return;
        }

        _timer ??= new UITimer(s_delay, Open);
        _timer.Start();
    }

    public bool Leave()
    {
        var wasOpen = _layer is not null;
        _owner = null;
        _timer?.Stop();
        _layer?.Close();
        return wasOpen;
    }

    private void Open()
    {
        if (_owner is not { Window: { } window, IsEffectivelyVisible: true } owner || Text is null)
        {
            return;
        }

        var row = new HStack(new TextBlock().Text(() => Text)) { Spacing = 16 };
        if (!keys.IsEmpty)
        {
            row.Add(new TextBlock(keys.ToString(window.Application!.KeyboardStyle)) { Kind = TextKind.Caption, Color = ThemeColor.InkFaint });
        }

        var place = new FloatPlace(owner, PopupSide.Bottom, new InsetsF64(0, 6));
        if (owner.Size.Height > MaxDistance && window.PointerPosition is { } pointer)
        {
            // Below the picture of the pointer.
            var origin = owner.GetPositionInWindow();
            place = place with { Margin = new InsetsF64(0, 18), Point = new PointF64(pointer.X - origin.X, pointer.Y - origin.Y) };
        }

        var plate = new FloatPlate(new Content(row)) { Padding = new InsetsF64(9, 5), IsSmall = true, IsHitTestVisible = false };
        Layer.OpenFloat(FloatKind.Tooltip, plate, owner, place, isDismissedOutside: false, layer =>
        {
            _layer = layer;
            layer.Closed += _ => _layer = null;
        });
    }

    private sealed class Content : Visual
    {
        public Content(HStack row)
        {
            row.MaxWidth = 260;
            AddChild(row);
        }

        protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Tooltip;

        protected override SizeHints OnMeasure(MeasureContext context) => context.MeasureChildren(context.Constraints, TextKind.BodySmall);
    }
}
