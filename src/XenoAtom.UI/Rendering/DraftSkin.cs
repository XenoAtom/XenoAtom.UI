// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the same controls with the same colors as another hand would: lines, no light and no shadow.</summary>
public class DraftSkin : Skin
{
    /// <inheritdoc/>
    public override ControlRenderer<Button> GetButton(Button button) => DraftButton.Default;

    /// <inheritdoc/>
    public override ControlRenderer<CheckBox> GetCheckBox(CheckBox box) => DraftCheckBox.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Plate> GetPlate(Plate plate) => DraftPlate.Default;

    /// <inheritdoc/>
    public override ControlRenderer<FloatPlate> GetFloatPlate(FloatPlate plate) => DraftFloatPlate.Default;

    /// <inheritdoc/>
    public override ControlRenderer<RadioButton> GetRadioButton(RadioButton button) => DraftRadioButton.Default;

    /// <inheritdoc/>
    public override ControlRenderer<SegmentButton> GetSegmentButton(SegmentButton segment) => DraftSegmentButton.Default;

    /// <inheritdoc/>
    public override ControlRenderer<SegmentedControl> GetSegmentedControl(SegmentedControl control) => DraftSegmentedControl.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Slider> GetSlider(Slider slider) => DraftSlider.Default;

    /// <inheritdoc/>
    public override ControlRenderer<Switch> GetSwitch(Switch control) => DraftSwitch.Default;

    /// <inheritdoc/>
    public override ControlRenderer<ToggleButton> GetToggleButton(ToggleButton button) => DraftToggleButton.Default;
}
