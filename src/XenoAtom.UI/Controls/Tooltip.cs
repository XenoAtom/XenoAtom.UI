// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Layout;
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
        if (_owner is not { SystemWindow: { } window, IsEffectivelyVisible: true } owner || Text is null || !ReferenceEquals(owner, _owner))
        {
            // The function of the text can also have done something for which the hint goes.
            return;
        }

        var style = window.Application!.KeyboardStyle;
        var keyText = keys.IsEmpty ? null : new TextBlock { Kind = TextKind.Caption, Color = ThemeColor.InkFaint }.Text(() => keys.ToString(style, UIStrings.Of(owner)));
        var place = new FloatPlace(owner, PopupSide.Bottom, new InsetsF64(0, 6));
        if (owner.Size.Height > MaxDistance && window.PointerPosition is { } pointer)
        {
            // Below the picture of the pointer.
            var origin = owner.GetPositionInWindow();
            place = place with { Margin = new InsetsF64(0, 18), Point = new PointF64(pointer.X - origin.X, pointer.Y - origin.Y) };
        }

        var plate = new FloatPlate(new Content(new TextBlock().Text(() => Text), keyText)) { IsSmall = true, IsHitTestVisible = false };
        try
        {
            Layer.OpenFloat(FloatKind.Tooltip, plate, owner, place, isDismissedOutside: false, layer =>
            {
                _layer = layer;
                layer.Closed += _ => _layer = null;
            });
        }
        catch when (_layer?.IsOpen != true)
        {
            _layer = null;
            throw;
        }
    }

    /// <summary>A text, and the keys at its end.</summary>
    private sealed class Content : Visual
    {
        private const double Gap = 12;

        // For texts of the usual size. What does not fit into one line becomes a narrow block, which the eye reads faster than two long lines.
        private const double LineLimit = 260;
        private const double BlockLimit = 190;

        private static readonly InsetsF64 s_line = new(9, 4);
        private static readonly InsetsF64 s_block = new(10, 7);

        private readonly TextBlock _text;
        private readonly TextBlock? _keys;

        public Content(TextBlock text, TextBlock? keys)
        {
            (_text, _keys) = (text, keys);
            AddChild(text);
            if (keys is not null)
            {
                AddChild(keys);
            }
        }

        protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Tooltip;

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            // The keys never break into two lines.
            var line = context.Measure(_text, LayoutConstraints.Unbounded, TextKind.BodySmall).Natural;
            var keys = _keys is null ? default : context.Measure(_keys, LayoutConstraints.Unbounded).Natural;
            var end = keys.Width > 0 ? keys.Width + context.Round(Gap) : 0;
            var isLine = IsLine(line.Width + end, Math.Min(LineLimit * context.Sizes.TextScale, context.Constraints.MaxWidth));
            var padding = context.Round(isLine ? s_line : s_block);
            var room = isLine ? line.Width : Math.Min((BlockLimit * context.Sizes.TextScale) - padding.Size.Width, context.Constraints.MaxWidth - padding.Size.Width - end);
            var text = context.Measure(_text, new LayoutConstraints(Math.Max(0, room), double.PositiveInfinity), TextKind.BodySmall).Natural;
            return new SizeHints(new SizeF64(text.Width + end, Math.Max(text.Height, keys.Height)) + padding.Size);
        }

        protected override void OnArrange(ArrangeContext context)
        {
            var bounds = context.Bounds;
            var isLine = bounds.Height < context.Measure(_text, LayoutConstraints.Unbounded).Natural.Height + (2 * s_block.Top);
            var place = bounds.Deflate(context.Round(isLine ? s_line : s_block));
            if (_keys is not null)
            {
                context.Arrange(_keys, place, HorizontalAlignment.End, VerticalAlignment.Top);
                place = new RectF64(place.Left, place.Top, Math.Max(place.Left, place.Right - context.Measure(_keys, LayoutConstraints.Unbounded).Natural.Width - context.Round(Gap)), place.Bottom);
            }

            context.Arrange(_text, place, HorizontalAlignment.Start, VerticalAlignment.Top);
        }

        private static bool IsLine(double width, double limit) => width + s_line.Size.Width <= limit;
    }
}
