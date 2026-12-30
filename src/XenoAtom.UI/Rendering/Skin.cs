// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>
/// How all controls look. It has one virtual method for each control. This class gives the renderers of Timbre, the design system of the framework.
/// </summary>
/// <remarks>
/// <para>Derive from it and override the methods of some controls. The others stay as they are.</para>
/// <para>
/// Nothing is registered: a control asks for its own renderer. NativeAOT leaves out the methods that nobody calls, and the renderers that only they
/// name.
/// </para>
/// </remarks>
public class Skin
{
    /// <summary>Gets the skin that is used without another one.</summary>
    public static Skin Default { get; } = new();

    /// <summary>Gets what draws a button.</summary>
    /// <param name="button">The button.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Button> GetButton(Button button) => TimbreButton.Default;

    /// <summary>Gets what draws a plate.</summary>
    /// <param name="plate">The plate.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<Plate> GetPlate(Plate plate) => TimbrePlate.Default;

    /// <summary>Gets what draws a field for text, such as a <see cref="TextBox"/>.</summary>
    /// <param name="field">The field.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<TextField> GetTextField(TextField field) => TimbreTextField.Default;

    /// <summary>Gets what draws a scroll viewer.</summary>
    /// <param name="viewer">The scroll viewer.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ScrollViewer> GetScrollViewer(ScrollViewer viewer) => TimbreScrollViewer.Default;

    /// <summary>Gets what draws a scroll bar.</summary>
    /// <param name="bar">The scroll bar.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<ScrollBar> GetScrollBar(ScrollBar bar) => TimbreScrollBar.Default;

    /// <summary>Gets what draws the plate of something that floats, such as a menu or a dialog.</summary>
    /// <param name="plate">The plate.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<FloatPlate> GetFloatPlate(FloatPlate plate) => TimbreFloatPlate.Default;

    /// <summary>Gets what draws an item of a menu.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<MenuItem> GetMenuItem(MenuItem item) => TimbreMenuItem.Default;

    /// <summary>Gets what draws the line between two groups of a menu.</summary>
    /// <param name="separator">The line.</param>
    /// <returns>The renderer.</returns>
    public virtual ControlRenderer<MenuSeparator> GetMenuSeparator(MenuSeparator separator) => TimbreMenuSeparator.Default;
}
