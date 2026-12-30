// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>
/// A visual whose look can be replaced from outside. It says what it is and what it does, and a <see cref="ControlRenderer{TControl}"/> says how
/// large it is and how it looks.
/// </summary>
public abstract class Control : Visual
{
    /// <summary>Initializes a new instance of the <see cref="Control"/> class.</summary>
    protected Control()
    {
    }

    /// <summary>Gets what draws this control in a skin: <c>=&gt; skin.GetButton(this)</c>.</summary>
    /// <param name="skin">The skin.</param>
    /// <returns>The renderer.</returns>
    /// <remarks>
    /// This is the only place that names the renderer of a control, so a program without the control does not have the renderer either. The answer must
    /// be the same instance each time.
    /// </remarks>
    protected abstract ControlRenderer GetRenderer(Skin skin);

    /// <summary>
    /// Gets the states that are on now and that the renderer shows, one bit for each: a pointer over the control, a control that is pressed or chosen. When one
    /// ends, the look with it fades into the new one. When one begins, the new look is there at once.
    /// </summary>
    /// <remarks>By default bit 0 is <see cref="Visual.IsHovered"/>. A control with other states adds them to the bits of its base class.</remarks>
    protected virtual int FadingStates => IsHovered ? 1 : 0;

    internal ControlRenderer GetRendererOf(Skin skin) => GetRenderer(skin);

    /// <summary>Gets <see cref="FadingStates"/>. A renderer that does not read a state is not called again for it.</summary>
    internal int GetFadingStates()
    {
        using var untracked = Run.Untracked();
        return FadingStates;
    }

    /// <inheritdoc/>
    protected sealed override SizeHints OnMeasure(MeasureContext context) => Scope!.GetRenderer(this).MeasureControl(this, context);

    /// <inheritdoc/>
    protected sealed override void OnArrange(ArrangeContext context) => Scope!.GetRenderer(this).ArrangeControl(this, context);

    /// <inheritdoc/>
    protected sealed override void OnRender(DrawContext context)
        => Scope!.GetRenderer(this).RenderControl(this, context, showsFocus: IsFocused && Window!.IsFocusVisible);
}
