// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>A number of the portal, or the three of a color. A boolean is 0 or 1.</summary>
internal readonly record struct PortalValue(double X, double Y = 0, double Z = 0);

/// <summary>
/// What the portal says. The names that all desktops share are in <c>org.freedesktop.appearance</c>. The others are of GNOME, and desktops that come from it have
/// them too.
/// </summary>
internal struct PortalValues
{
    private const string Appearance = "org.freedesktop.appearance", Interface = "org.gnome.desktop.interface", Access = "org.gnome.desktop.a11y.interface", Mouse = "org.gnome.desktop.peripherals.mouse";

    private PortalValue? _accent, _contrast, _reducedMotion, _highContrast, _animations, _textScale, _blinks, _blinkTime, _doubleClick;

    /// <summary>Gets the groups that are asked for.</summary>
    public static ReadOnlySpan<string> Groups => new[] { Appearance, Interface, Access, Mouse };

    /// <summary>Takes a value.</summary>
    /// <returns>Whether it is another one than before, of those that count.</returns>
    public bool Set(string group, string name, PortalValue? value)
    {
        switch (group, name)
        {
            case (Appearance, "accent-color"):
                return Set(ref _accent, value);
            case (Appearance, "contrast"):
                return Set(ref _contrast, value);
            case (Appearance, "reduced-motion"):
                return Set(ref _reducedMotion, value);
            case (Access, "high-contrast"):
                return Set(ref _highContrast, value);
            case (Interface, "enable-animations"):
                return Set(ref _animations, value);
            case (Interface, "text-scaling-factor"):
                return Set(ref _textScale, value);
            case (Interface, "cursor-blink"):
                return Set(ref _blinks, value);
            case (Interface, "cursor-blink-time"):
                return Set(ref _blinkTime, value);
            case (Mouse, "double-click"):
                return Set(ref _doubleClick, value);
            default:
                return false;
        }
    }

    public readonly SystemSettings GetSettings() => new()
    {
        IsHighContrast = _contrast?.X == 1 || _highContrast?.X == 1 ? true : _contrast is null && _highContrast is null ? null : false,
        HasReducedMotion = _reducedMotion?.X == 1 || _animations?.X == 0 ? true : _reducedMotion is null && _animations is null ? null : false,
        Accent = GetAccent(),
        TextScale = _textScale?.X,
        DoubleClickTime = GetTime(_doubleClick?.X),

        // The time of GNOME is for both, shown and hidden.
        CaretBlinkTime = _blinks?.X == 0 ? TimeSpan.Zero : GetTime(_blinkTime?.X / 2),
    };

    /// <summary>Gets the accent. Numbers outside of a color mean that the user has not chosen one.</summary>
    private readonly Color? GetAccent()
        => _accent is { } color && IsPart(color.X) && IsPart(color.Y) && IsPart(color.Z) ? Color.FromSrgb(ToByte(color.X), ToByte(color.Y), ToByte(color.Z)) : null;

    private static bool IsPart(double value) => value is >= 0 and <= 1;

    private static byte ToByte(double value) => (byte)Math.Round(value * 255);

    private static TimeSpan? GetTime(double? milliseconds) => milliseconds is > 0 and < 60_000 ? TimeSpan.FromMilliseconds(milliseconds.Value) : null;

    private static bool Set(ref PortalValue? field, PortalValue? value)
    {
        var isNew = field != value;
        field = value;
        return isNew;
    }
}
