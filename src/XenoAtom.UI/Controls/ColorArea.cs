// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>
/// The area of a <see cref="ColorPanel"/> in which somebody chooses two parts of a color at once: saturation to the side and brightness up, or chroma and lightness for
/// <see cref="ColorModel.Oklch"/>. The panel makes it, and <see cref="Skin.GetColorArea"/> draws it.
/// </summary>
/// <remarks>
/// The arrows go by a hundredth of each way, ten times as far with Shift. Page Up and Page Down do so up and down, and Home and End go to both ends of the side. Escape takes a
/// drag back while the hand holds the handle.
/// </remarks>
public sealed partial class ColorArea : Control
{
    private const int LargeStep = 10;

    private readonly ColorPanel _panel;

    // A change that has not ended: whether somebody has moved the handle, and whether a program has a part in it.
    private bool _isChanging;
    private bool _isMoved;
    private bool _isOfProgram;

    // The key that changes the color while it is down.
    private HeldKey _key;

    // Where the hand holds the handle, from its center.
    private SizeF64 _grip;

    internal ColorArea(ColorPanel panel) => _panel = panel;

    /// <summary>Gets whether somebody holds the handle.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsPressed { get; private set; }

    /// <summary>Gets whether it shows chroma and lightness of <see cref="ColorModel.Oklch"/>, and not saturation and brightness of <see cref="ColorModel.Hsv"/>.</summary>
    public ColorModel Model => _panel.AreaModel;

    /// <summary>Gets the hue of the colors in it.</summary>
    public double Hue => Point.Hue;

    /// <summary>Gets the color of now, without its alpha.</summary>
    public Color Color => ((Color)Point.Rgba).WithAlpha(1);

    /// <summary>Gets the place of the handle. Its size comes from the theme, and it is always inside.</summary>
    public RectF64 Handle
    {
        get
        {
            var side = GetHandleSide(Scope!.Sizes);
            var center = GetPlace(Point);
            return RectF64.FromSize(center.X - (side / 2), center.Y - (side / 2), side, side);
        }
    }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    /// <inheritdoc/>
    /// <remarks>A finger moves the handle.</remarks>
    protected internal override DragDirections TouchDrag => DragDirections.Both;

    /// <summary>Gets the small picture with the colors, for all skins.</summary>
    internal ColorAreaPicture Picture { get; } = new();

    internal ColorPoint Point => _panel.GetPoint(_panel.AreaModel);

    private bool CanWrite => IsEffectivelyEnabled && _panel.CanChange;

    private double Most => Model == ColorModel.Oklch ? ColorPoint.MostChroma : 100;

    private double MostUp => Model == ColorModel.Oklch ? 1 : 100;

    /// <summary>For a renderer: gets the color at a place.</summary>
    /// <param name="place">The place. Beyond the way of the handle it is the color at its end.</param>
    /// <param name="color">The color, or the nearest one that sRGB has.</param>
    /// <returns>Whether sRGB has the color itself.</returns>
    public bool TryGetColor(PointF64 place, out Color color)
    {
        var (side, up) = GetValues(place);
        return Model == ColorModel.Oklch ? ColorPoint.TryGetColor(ColorModel.Oklch, up, side, Hue, out color) : ColorPoint.TryGetColor(ColorModel.Hsv, Hue, side, up, out color);
    }

    /// <summary>Gets the side of the handle, which is a circle.</summary>
    internal static double GetHandleSide(ThemeSizes sizes) => sizes.SmallIcon;

    /// <summary>Gets the place for a chroma and a lightness, or for a saturation and a brightness.</summary>
    internal PointF64 GetPlace(double side, double up)
    {
        var (start, width, height) = GetWay();
        var x = Math.Clamp(side / Most, 0, 1);
        return new PointF64(start + (width * (IsRightToLeft ? 1 - x : x)), start + (height * (1 - Math.Clamp(up / MostUp, 0, 1))));
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetColorArea(this);
    }

    /// <inheritdoc/>
    /// <remarks>For a screen reader it is a slider to the side whose text has both values. The faders of the model have each one alone.</remarks>
    protected internal override void Describe(ref Semantics semantics)
    {
        var (strings, point, isOklch) = (UIStrings.Of(this), Point, Model == ColorModel.Oklch);
        semantics.Role = Role.Slider;
        semantics.Name = isOklch ? strings.ChromaAndLightness : strings.SaturationAndBrightness;
        semantics.Value = isOklch
            ? string.Create(CultureInfo.CurrentCulture, $"{strings.Chroma} {point.Second:0.000}, {strings.Lightness} {point.First:0.000}")
            : string.Create(CultureInfo.CurrentCulture, $"{strings.Saturation} {point.Second / 100:P0}, {strings.Brightness} {point.Third / 100:P0}");
        semantics.Range = new SemanticRange(point.Second, 0, Most, GetStep(isUp: false));
        if (IsPressed)
        {
            semantics.States |= SemanticStates.Pressed;
        }

        if (_panel.CanChange)
        {
            semantics.Actions |= SemanticActions.Increase | SemanticActions.Decrease | SemanticActions.SetValue;
        }
        else
        {
            semantics.States |= SemanticStates.ReadOnly;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        double side;
        switch (request.Action)
        {
            case SemanticActions.Increase or SemanticActions.Decrease:
                side = Point.Second + (request.Action == SemanticActions.Increase ? GetStep(isUp: false) : -GetStep(isUp: false));
                break;
            case SemanticActions.SetValue:
                if (!double.TryParse(request.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out side) || !double.IsFinite(side))
                {
                    return false;
                }

                break;
            default:
                return base.OnAction(request);
        }

        if (!CanWrite)
        {
            return false;
        }

        // It is a change of its own. One of a person that has not ended is over with it.
        Commit();
        Change(side, Up);
        Commit();
        return true;
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left)
        {
            return;
        }

        e.IsHandled = true;
        if (!CanWrite)
        {
            return;
        }

        Commit();
        IsPressed = true;
        Begin();
        var (position, held, handle) = (e.GetPosition(this), e.GetHeldPosition(this), Handle);
        var isOnHandle = handle.Contains(position);

        // On its way to its place, the area is seen away from there. The grip has this distance too.
        _grip = held - (isOnHandle ? handle.Center : position);
        if (!isOnHandle)
        {
            MoveTo(held);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (IsPressed)
        {
            e.IsHandled = true;
            if (e.IsDragging || _isMoved)
            {
                MoveTo(e.GetHeldPosition(this));
            }
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left && IsPressed)
        {
            e.IsHandled = true;
            if (e.IsDragging || _isMoved)
            {
                MoveTo(e.GetHeldPosition(this));
            }

            Commit();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled()
    {
        if (IsPressed)
        {
            GoBack();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (IsPressed)
        {
            // The hand has the handle. Only Escape means it.
            if (e.Key == Key.Escape && e.Modifiers == KeyModifiers.None)
            {
                e.IsHandled = true;
                GoBack();
            }

            return;
        }

        var isLarge = e.Modifiers == KeyModifiers.Shift;
        if ((e.Modifiers != KeyModifiers.None && !isLarge) || !CanWrite)
        {
            return;
        }

        var (steps, forth) = (isLarge ? LargeStep : 1, IsRightToLeft ? -1 : 1);
        (double Side, double Up)? next = e.Key switch
        {
            Key.Right => (Step(forth * steps, isUp: false), Up),
            Key.Left => (Step(-forth * steps, isUp: false), Up),
            Key.Up => (Point.Second, Step(steps, isUp: true)),
            Key.Down => (Point.Second, Step(-steps, isUp: true)),
            Key.PageUp => (Point.Second, Step(LargeStep, isUp: true)),
            Key.PageDown => (Point.Second, Step(-LargeStep, isUp: true)),
            Key.Home => (0, Up),
            Key.End => (Most, Up),
            _ => null,
        };
        if (next is var (side, up))
        {
            (e.IsHandled, _key) = (true, new HeldKey(e));
            Change(side, up);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyUp(ref KeyEvent e)
    {
        // A key that is held changes the color again and again, and this is one change. Another key does not end it.
        if (!IsPressed && _isChanging && _key.IsOf(e))
        {
            e.IsHandled = true;
            Commit();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyCanceled() => CommitKeys();

    /// <inheritdoc/>
    protected internal override void OnFocusLost() => CommitKeys();

    /// <inheritdoc/>
    protected override void OnDetached() => (_isChanging, IsPressed) = (false, false);

    private double Up => Model == ColorModel.Oklch ? Point.First : Point.Third;

    /// <summary>Gets where the center of the handle can be: it begins inside, so that the handle is never cut off.</summary>
    private (double Start, double Width, double Height) GetWay()
    {
        var side = GetHandleSide(Scope!.Sizes);
        return (side / 2, Math.Max(0, Size.Width - side), Math.Max(0, Size.Height - side));
    }

    private PointF64 GetPlace(in ColorPoint point) => GetPlace(point.Second, point.Model == ColorModel.Oklch ? point.First : point.Third);

    /// <summary>Gets the two values at a place. Beyond the way of the handle they are those at its ends.</summary>
    internal (double Side, double Up) GetValues(PointF64 place)
    {
        var (start, width, height) = GetWay();
        var x = width > 0 ? Math.Clamp((place.X - start) / width, 0, 1) : 0;
        var y = height > 0 ? Math.Clamp((place.Y - start) / height, 0, 1) : 0;
        return ((IsRightToLeft ? 1 - x : x) * Most, (1 - y) * MostUp);
    }

    private double GetStep(bool isUp) => ColorFader.GetKeyStep(isUp ? Model == ColorModel.Oklch ? ColorFaderKind.Lightness : ColorFaderKind.Brightness : Model == ColorModel.Oklch ? ColorFaderKind.Chroma : ColorFaderKind.Saturation, Model);

    private double Step(int steps, bool isUp) => RangeMath.StepBy(isUp ? Up : Point.Second, steps, 0, isUp ? MostUp : Most, GetStep(isUp));

    private void MoveTo(PointF64 position)
    {
        var (side, up) = GetValues(position - _grip);
        Change(side, up);
    }

    private void Begin()
    {
        if (!_isChanging)
        {
            (_isChanging, _isMoved, _isOfProgram) = (true, false, false);
        }
    }

    private void Change(double side, double up)
    {
        Begin();
        var point = Point;
        var next = Model == ColorModel.Oklch
            ? ColorPoint.At(ColorModel.Oklch, up, Math.Clamp(side, 0, Most), point.Third, point.Alpha)
            : ColorPoint.At(ColorModel.Hsv, point.First, Math.Clamp(side, 0, Most), up, point.Alpha);
        if (!next.IsAt(point) && _panel.CanChange)
        {
            _isMoved = true;
            _isOfProgram |= SystemWindow?.PersonActedAt is null;
            _panel.Set(next);
        }
    }

    /// <summary>Ends a change. The app hears of it when somebody has moved the handle.</summary>
    private void Commit()
    {
        if (End())
        {
            using var act = ProgramAct.BeginIf(_isOfProgram);
            _panel.CommitMove();
        }
    }

    private void CommitKeys()
    {
        if (!IsPressed)
        {
            Commit();
        }
    }

    /// <summary>Ends a change, and the color is the one before it.</summary>
    private void GoBack()
    {
        if (End())
        {
            _panel.TakeBack();
        }
    }

    /// <summary>Ends a change.</summary>
    /// <returns>Whether there was one, and somebody has moved the handle.</returns>
    private bool End()
    {
        var isMoved = _isChanging && _isMoved;
        (_isChanging, IsPressed) = (false, false);
        return isMoved;
    }
}
