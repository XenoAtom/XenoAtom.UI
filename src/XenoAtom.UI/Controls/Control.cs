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

    internal ControlRenderer GetRendererOf(Skin skin) => GetRenderer(skin);

    /// <inheritdoc/>
    protected sealed override SizeHints OnMeasure(MeasureContext context) => Scope!.GetRenderer(this).MeasureControl(this, context);

    /// <inheritdoc/>
    protected sealed override void OnArrange(ArrangeContext context) => Scope!.GetRenderer(this).ArrangeControl(this, context);

    /// <inheritdoc/>
    protected sealed override void OnRender(DrawContext context)
        => Scope!.GetRenderer(this).RenderControl(this, context, showsFocus: IsFocused && Window!.IsFocusVisible);
}
