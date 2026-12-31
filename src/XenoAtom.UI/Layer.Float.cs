// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI;

/// <summary>The part of a layer for what floats at a visual, such as a menu. It has the shadow of the theme. It is there and gone at once, or comes and goes softly with <see cref="Theme.AnimatesControls"/>.</summary>
internal sealed partial class Layer
{
    /// <summary>Opens a layer for something that opens again and again. Each time it is another layer, and the content goes from one to the next.</summary>
    /// <param name="kind">What it is.</param>
    /// <param name="content">The content.</param>
    /// <param name="owner">The visual to which it belongs. It has the theme.</param>
    /// <param name="place">Where the content stands.</param>
    /// <param name="isDismissedOutside">Whether a press beside it closes it.</param>
    /// <param name="opening">Gets the layer before it opens. What comes into the window with it can ask for it.</param>
    /// <exception cref="InvalidOperationException">The owner is not in a window, or this is not the UI thread.</exception>
    public static void OpenFloat(FloatKind kind, Visual content, Visual owner, in FloatPlace place, bool isDismissedOutside, Action<Layer> opening)
    {
        var theme = GetTheme(owner);
        if (!IsSeen(owner) || !IsSeen(place.Anchor))
        {
            // It would close with the next frame. Who hears of this can open it again, and there would be no end.
            return;
        }

        var layer = new Layer
        {
            Content = content,
            Anchor = place.Anchor,
            AnchorPoint = place.Point,
            AnchorMargin = place.Margin,
            Side = place.Side,
            IsDismissedOutside = isDismissedOutside,
            KeepsInnerLayers = kind is FloatKind.Menu or FloatKind.Submenu,
            KeepsKeys = kind is FloatKind.Menu or FloatKind.Submenu or FloatKind.List,
            IsInner = kind == FloatKind.Submenu,
            IsPassive = kind == FloatKind.Tooltip,
            PassesPress = kind == FloatKind.Suggestions,
            HasFloatShadow = true,
            ShadowRadius = kind == FloatKind.Tooltip ? theme.Sizes.ControlRadius : theme.Sizes.PlateRadius,
        };
        layer.SetControlTransition(Transition.Fade, Motion.Sixteenth, Motion.Grace);
        layer.Closed += _ => layer.Frame.Content = null;
        opening(layer);
        try
        {
            layer.Open(owner);
        }
        catch when (!layer.IsOpen)
        {
            layer.Frame.Content = null;
            throw;
        }

        static bool IsSeen(Visual visual) => visual is { IsEffectivelyVisible: true, IsLeaving: false };
    }

    /// <summary>Opens a layer with a dialog: in the middle of the window, over a scrim that keeps all that is behind it from being used.</summary>
    /// <param name="title">The name for a screen reader.</param>
    /// <param name="content">The content.</param>
    /// <param name="owner">The visual to which it belongs. It has the theme.</param>
    /// <param name="isOfSecret">Whether it says something about a secret. Then nobody may read it.</param>
    /// <param name="opening">Gets the layer before it opens.</param>
    /// <exception cref="InvalidOperationException">The owner is not in a window, or this is not the UI thread.</exception>
    public static void OpenDialog(string title, Visual content, Visual owner, bool isOfSecret, Action<Layer> opening)
    {
        var theme = GetTheme(owner);
        var layer = new Layer
        {
            Name = isOfSecret ? null : title,
            IsOfSecret = isOfSecret,
            Content = content,
            IsModal = true,
            Scrim = ThemeColor.Scrim,
            HasFloatShadow = true,
            ShadowRadius = theme.Sizes.PlateRadius,
        };
        layer.SetControlTransition(GrowFrom(owner), Motion.Eighth, Motion.Sixteenth);
        opening(layer);
        layer.Open(owner);
    }

    /// <summary>Creates the layer for the messages of a window, in its lower corner. The pointer goes past them.</summary>
    public static Layer CreateToasts(Visual content)
    {
        var layer = new Layer { Content = content, IsPassive = true, IsInCorner = true };
        layer.SetControlTransition(Transition.Fade, Motion.Eighth, Motion.Eighth);
        return layer;
    }

    /// <summary>Lets something in the middle of the window grow from a visual. The picture grows around the middle, and slides so that the place of the visual stands still.</summary>
    private static Transition GrowFrom(Visual owner)
    {
        const double Scale = .96;
        var (window, place) = (owner.SystemWindow!.Size, owner.GetPositionInWindow());
        var way = new SizeF64(place.X + ((owner.Size.Width - window.Width) / 2), place.Y + ((owner.Size.Height - window.Height) / 2));
        return Transition.Fade.And(Transition.Grow(Scale)).And(Transition.Slide(Limit(way.Width, window.Width), Limit(way.Height, window.Height)));

        // What is scrolled away is outside of the window.
        static double Limit(double way, double size) => Math.Clamp(way, -size / 2, size / 2) * (1 - Scale);
    }

    private static Theme GetTheme(Visual owner)
    {
        owner.VerifyAccess();
        return owner is { SystemWindow: not null, Scope.Theme: { } theme } ? theme : throw new InvalidOperationException($"{owner} is not in a window.");
    }
}

/// <summary>What floats.</summary>
internal enum FloatKind
{
    /// <summary>Something with any content.</summary>
    Popup,

    /// <summary>A menu. It keeps all keys, and closes itself what was opened in it.</summary>
    Menu,

    /// <summary>A menu that was opened in another one.</summary>
    Submenu,

    /// <summary>The choices of a control. It keeps all keys.</summary>
    List,

    /// <summary>Choices that help somebody who writes in a field, which keeps the keyboard. A press beside them closes them, and does what it does there.</summary>
    Suggestions,

    /// <summary>A hint. The pointer goes through it.</summary>
    Tooltip,
}

/// <summary>Content of a layer that lies over its anchor, so that a part of it is where the anchor has the same.</summary>
internal interface ILiesOver
{
    /// <summary>Gets whether it still has something to show for its anchor. Otherwise its layer closes.</summary>
    bool HasReason { get; }

    /// <summary>Gets the part that belongs over the anchor. It is called after the content was measured.</summary>
    /// <param name="height">The height that the content wants.</param>
    /// <param name="anchorHeight">The height of the anchor.</param>
    /// <returns>See <see cref="PopupPlacement.Line"/> and <see cref="PopupPlacement.SmallestHeight"/>.</returns>
    (double Line, double SmallestHeight) GetLine(double height, double anchorHeight);

    /// <summary>Hears where the content is, before it is arranged.</summary>
    /// <param name="shift">How far its upper edge is below the place that it wanted. So much of its content belongs out of sight.</param>
    void OnPlaced(double shift);
}

/// <summary>Content of a layer that hears of what the user does beside it, such as a menu that goes over to the next one.</summary>
internal interface IHearsOutside
{
    /// <summary>The pointer moves beside the content.</summary>
    /// <param name="position">Its place in the window.</param>
    void OnPointerMovedOutside(PointF64 position);

    /// <summary>The user presses beside the content.</summary>
    /// <param name="position">The place in the window.</param>
    /// <param name="target">The visual that gets the press now, or <see langword="null"/> when the content has used it.</param>
    /// <returns>Whether the content knows what to do with it. Otherwise the layer closes.</returns>
    bool OnPressedOutside(PointF64 position, out Visual? target);
}

/// <summary>Where something floats.</summary>
/// <param name="Anchor">The visual at which it stands.</param>
/// <param name="Side">The side of the visual.</param>
/// <param name="Margin">The space around the visual. On the side it is a distance.</param>
/// <param name="Point">A point in the visual instead of the whole one.</param>
internal readonly record struct FloatPlace(Visual Anchor, PopupSide Side, InsetsF64 Margin, PointF64? Point = null);
