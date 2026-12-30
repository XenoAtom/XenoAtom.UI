// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// A color by its role in the <see cref="Theme"/>, or a color as it is. A property that has "the red of errors" is right in each theme.
/// </summary>
public readonly partial struct ThemeColor : IEquatable<ThemeColor>
{
    private readonly Color _color;

    /// <summary>Creates a color that is the same in each theme.</summary>
    /// <param name="color">The color.</param>
    public ThemeColor(Color color)
    {
        Role = ColorRole.None;
        _color = color;
    }

    internal ThemeColor(ColorRole role) => Role = role;

    /// <summary>Gets the color that the visual around gives, such as the ink of a button for its text. This is the default.</summary>
    public static ThemeColor Inherited => default;

    /// <summary>Gets the role: the window itself, seen in the seams between plates. Never put text on it.</summary>
    public static ThemeColor Chassis => new(ColorRole.Chassis);

    /// <summary>Gets the role: a pane of the window. Text and controls stand on it.</summary>
    public static ThemeColor Plate => new(ColorRole.Plate);

    /// <summary>Gets the role: a quieter pane: navigation, title bar, status bar.</summary>
    public static ThemeColor PlateLow => new(ColorRole.PlateLow);

    /// <summary>Gets the role: a control that can be pressed.</summary>
    public static ThemeColor Key => new(ColorRole.Key);

    /// <summary>Gets the role: the same with the pointer over it.</summary>
    public static ThemeColor KeyHover => new(ColorRole.KeyHover);

    /// <summary>Gets the role: the same while it is pressed.</summary>
    public static ThemeColor KeyDown => new(ColorRole.KeyDown);

    /// <summary>Gets the role: a field cut into the plate: a text box, the track of a slider.</summary>
    public static ThemeColor Well => new(ColorRole.Well);

    /// <summary>Gets the role: what floats above the plates: menus, tooltips, dialogs.</summary>
    public static ThemeColor Float => new(ColorRole.Float);

    /// <summary>Gets the role: the light on the upper edge of a plate.</summary>
    public static ThemeColor Edge => new(ColorRole.Edge);

    /// <summary>Gets the role: the light on the upper edge of a key.</summary>
    public static ThemeColor KeyEdge => new(ColorRole.KeyEdge);

    /// <summary>Gets the role: the light on the upper edge of an azure key.</summary>
    public static ThemeColor AccentEdge => new(ColorRole.AccentEdge);

    /// <summary>Gets the role: what is chosen in a list that does not have the keyboard.</summary>
    public static ThemeColor Choice => new(ColorRole.Choice);

    /// <summary>Gets the role: a hairline between two groups.</summary>
    public static ThemeColor Line => new(ColorRole.Line);

    /// <summary>Gets the role: a line that has to be seen, such as the edge of a control in high contrast.</summary>
    public static ThemeColor LineStrong => new(ColorRole.LineStrong);

    /// <summary>Gets the role: text that is read first, and values.</summary>
    public static ThemeColor Ink => new(ColorRole.Ink);

    /// <summary>Gets the role: text that goes with it, and icons.</summary>
    public static ThemeColor InkSoft => new(ColorRole.InkSoft);

    /// <summary>Gets the role: units, hints and engraved labels.</summary>
    public static ThemeColor InkFaint => new(ColorRole.InkFaint);

    /// <summary>Gets the role: a control that cannot be used now.</summary>
    public static ThemeColor InkOff => new(ColorRole.InkOff);

    /// <summary>Gets the role: azure, what the user does: focus, the main action, a value that is set.</summary>
    public static ThemeColor Accent => new(ColorRole.Accent);

    /// <summary>Gets the role: azure with the pointer over it.</summary>
    public static ThemeColor AccentHover => new(ColorRole.AccentHover);

    /// <summary>Gets the role: azure while it is pressed.</summary>
    public static ThemeColor AccentDown => new(ColorRole.AccentDown);

    /// <summary>Gets the role: the selection, where the keyboard is.</summary>
    public static ThemeColor AccentSoft => new(ColorRole.AccentSoft);

    /// <summary>Gets the role: text and marks on azure.</summary>
    public static ThemeColor OnAccent => new(ColorRole.OnAccent);

    /// <summary>Gets the role: azure as text or as a thin line.</summary>
    public static ThemeColor AccentInk => new(ColorRole.AccentInk);

    /// <summary>Gets the role: ember, what the machine does now: progress, live curves.</summary>
    public static ThemeColor Signal => new(ColorRole.Signal);

    /// <summary>Gets the role: a quiet ground for a message about work that runs.</summary>
    public static ThemeColor SignalSoft => new(ColorRole.SignalSoft);

    /// <summary>Gets the role: ember as text.</summary>
    public static ThemeColor SignalInk => new(ColorRole.SignalInk);

    /// <summary>Gets the role: a lamp: it runs.</summary>
    public static ThemeColor Ok => new(ColorRole.Ok);

    /// <summary>Gets the role: a good state as text.</summary>
    public static ThemeColor OkInk => new(ColorRole.OkInk);

    /// <summary>Gets the role: a lamp: somebody should look at it.</summary>
    public static ThemeColor Caution => new(ColorRole.Caution);

    /// <summary>Gets the role: a warning as text.</summary>
    public static ThemeColor CautionInk => new(ColorRole.CautionInk);

    /// <summary>Gets the role: a lamp: it failed.</summary>
    public static ThemeColor Fault => new(ColorRole.Fault);

    /// <summary>Gets the role: an error as text.</summary>
    public static ThemeColor FaultInk => new(ColorRole.FaultInk);

    /// <summary>Gets the role: the ground of a row or a mark with the pointer over it. It is translucent, and lies on what is there.</summary>
    public static ThemeColor Hover => new(ColorRole.Hover);

    /// <summary>Gets the role: the shade around what stands above a plate. It is translucent.</summary>
    public static ThemeColor Shade => new(ColorRole.Shade);

    /// <summary>Gets the role: what is not filled, such as a lamp that is off, or the part of a track without a value.</summary>
    public static ThemeColor Rest => new(ColorRole.Rest);

    /// <summary>Gets the role: the light around something azure in the dark. It is transparent in the other themes.</summary>
    public static ThemeColor GlowAccent => new(ColorRole.GlowAccent);

    /// <summary>Gets the role: the light around something ember in the dark. It is transparent in the other themes.</summary>
    public static ThemeColor GlowSignal => new(ColorRole.GlowSignal);

    /// <summary>Gets the role: a quiet ground for a message about something good.</summary>
    public static ThemeColor OkSoft => new(ColorRole.OkSoft);

    /// <summary>Gets the role: a quiet ground for a warning, and for a text that was found.</summary>
    public static ThemeColor CautionSoft => new(ColorRole.CautionSoft);

    /// <summary>Gets the role: a quiet ground for a message about an error.</summary>
    public static ThemeColor FaultSoft => new(ColorRole.FaultSoft);

    /// <summary>Gets the role: text and marks on the color of an error.</summary>
    public static ThemeColor OnFault => new(ColorRole.OnFault);

    /// <summary>Gets the role: text and marks on ember.</summary>
    public static ThemeColor OnSignal => new(ColorRole.OnSignal);

    /// <summary>Gets the role: what lies over all that is behind a dialog. It is translucent.</summary>
    public static ThemeColor Scrim => new(ColorRole.Scrim);

    /// <summary>Gets the role: what the user moves: the thumb of a slider, of a switch, of a knob.</summary>
    public static ThemeColor Cap => new(ColorRole.Cap);

    /// <summary>Gets the role: the light on the upper edge of a cap.</summary>
    public static ThemeColor CapEdge => new(ColorRole.CapEdge);

    /// <summary>Gets the role: the line on a cap that says where it stands.</summary>
    public static ThemeColor CapLine => new(ColorRole.CapLine);

    /// <summary>Gets the role: the same line where the cap shows a value that is set.</summary>
    public static ThemeColor CapValue => new(ColorRole.CapValue);

    /// <summary>Gets the role: the first curve of a chart.</summary>
    public static ThemeColor Chart1 => new(ColorRole.Chart1);

    /// <summary>Gets the role: the second curve of a chart.</summary>
    public static ThemeColor Chart2 => new(ColorRole.Chart2);

    /// <summary>Gets the role: the third curve of a chart.</summary>
    public static ThemeColor Chart3 => new(ColorRole.Chart3);

    /// <summary>Gets the role: the fourth curve of a chart.</summary>
    public static ThemeColor Chart4 => new(ColorRole.Chart4);

    /// <summary>Gets the role: the fifth curve of a chart.</summary>
    public static ThemeColor Chart5 => new(ColorRole.Chart5);

    /// <summary>Gets the role: the sixth curve of a chart.</summary>
    public static ThemeColor Chart6 => new(ColorRole.Chart6);

    /// <summary>Gets the role: violet, the name of a type in code.</summary>
    public static ThemeColor CodeType => new(ColorRole.CodeType);

    /// <summary>Gets the role: teal, the name of a method or a property in code.</summary>
    public static ThemeColor CodeName => new(ColorRole.CodeName);

    internal ColorRole Role { get; }

    internal Color Color => _color;

    /// <summary>Gets whether this is <see cref="Inherited"/>.</summary>
    public bool IsInherited => Role == ColorRole.Inherited;

    /// <summary>Creates a color that is the same in each theme.</summary>
    /// <param name="color">The color.</param>
    public static implicit operator ThemeColor(Color color) => new(color);

    /// <inheritdoc/>
    public bool Equals(ThemeColor other) => Role == other.Role && _color.Equals(other._color);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ThemeColor other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Role, _color);

    /// <inheritdoc/>
    public override string ToString() => Role == ColorRole.None ? _color.ToString() : Role.ToString();

    /// <summary>Compares two colors.</summary>
    /// <param name="left">The first one.</param>
    /// <param name="right">The second one.</param>
    /// <returns>Whether both are the same role, or the same color.</returns>
    public static bool operator ==(ThemeColor left, ThemeColor right) => left.Equals(right);

    /// <summary>Compares two colors.</summary>
    /// <param name="left">The first one.</param>
    /// <param name="right">The second one.</param>
    /// <returns>Whether they are different.</returns>
    public static bool operator !=(ThemeColor left, ThemeColor right) => !left.Equals(right);
}
