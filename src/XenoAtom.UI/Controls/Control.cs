// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>
/// A visual whose look can be replaced from outside. It says what it is and what it does, and a <see cref="ControlRenderer{TControl}"/> says how
/// large it is and how it looks.
/// </summary>
public abstract class Control : Visual
{
    private KeptByRenderer? _kept;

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
    /// Gets the states that are on now and whose end fades, one bit for each. A state that begins is there at once in any case. By default there are none: all of them end at once too.
    /// </summary>
    /// <remarks>
    /// <para>How long it takes is <see cref="MotionSettings.State"/>. A control with more states adds them to the bits of its base class.</para>
    /// <para>
    /// A control that stands alone, such as a <see cref="Button"/>, has the pointer over it here. One that stands in a row, such as an item of a list or a tab, never does: a pointer that moves over the
    /// row would leave a trail. Neither does one that the hand holds, such as a <see cref="Slider"/>.
    /// </para>
    /// </remarks>
    protected virtual int FadingStates => 0;

    /// <summary>Gets the renderer that a property of the control names, such as <see cref="Spinner.Look"/>. It comes before each one that <c>Use</c> or a skin gives.</summary>
    internal virtual ControlRenderer? OwnLook => null;

    /// <summary>Gets whether a renderer can make this control of other visuals. One that places its parts itself all the time cannot be made so.</summary>
    internal virtual bool IsComposable => true;

    internal ControlRenderer GetRendererOf(Skin skin) => GetRenderer(skin);

    /// <summary>Gets what a renderer keeps for this control.</summary>
    /// <param name="renderer">The renderer. What another one has kept is dropped.</param>
    /// <param name="create">Makes it when there is nothing.</param>
    internal T GetKept<T>(ControlRenderer renderer, Func<T> create)
        where T : class
    {
        if (_kept is { } kept && ReferenceEquals(kept.Renderer, renderer) && kept.Value is T value)
        {
            return value;
        }

        DropKept();
        value = create();
        _kept = new KeptByRenderer(renderer, value);
        return value;
    }

    /// <summary>Gives this control the visuals that its renderer of now makes, or takes those of another one away.</summary>
    internal void Compose()
    {
        var renderer = Scope!.GetRenderer(this);
        if (!IsComposedFor(renderer))
        {
            SetComposition(renderer.Compose(this));
        }
    }

    /// <inheritdoc/>
    internal sealed override void StartBuild(Window window)
    {
        using var untracked = Run.Untracked();
        try
        {
            Compose();
        }
        catch (Exception) when (Composition is null)
        {
            // It is the renderer that has failed. It does so again when the control is measured, and there a component around it can show it.
        }
    }

    /// <inheritdoc/>
    internal sealed override void EndBuild() => DropKept();

    /// <summary>Gets <see cref="FadingStates"/>. A renderer that does not read a state is not called again for it.</summary>
    internal int GetFadingStates()
    {
        using var untracked = Run.Untracked();
        return FadingStates;
    }

    /// <inheritdoc/>
    protected sealed override SizeHints OnMeasure(MeasureContext context)
    {
        var renderer = Scope!.GetRenderer(this);
        if (_kept is { } kept && !ReferenceEquals(kept.Renderer, renderer))
        {
            DropKept();
        }

        if (!IsComposedFor(renderer))
        {
            // The queue does this before it goes on, and then measures again. One of the two is composed.
            SystemWindow!.Queue.Enqueue((renderer.IsComposed ? renderer : Composition!.Renderer).CreateComposeRun(this));
            return default;
        }

        return renderer.MeasureControl(this, context);
    }

    /// <inheritdoc/>
    protected sealed override void OnArrange(ArrangeContext context) => Scope!.GetRenderer(this).ArrangeControl(this, context);

    /// <inheritdoc/>
    protected sealed override void OnRender(DrawContext context)
    {
        Scope!.GetRenderer(this).RenderControl(this, context, showsFocus: IsFocused && SystemWindow!.IsFocusVisible);
        using var untracked = Run.Untracked();
        CheckRange();
    }

    /// <summary>Looks whether the value that was drawn is in the range of this control, see <see cref="RangeWarning"/>.</summary>
    private protected virtual void CheckRange()
    {
    }

    private bool IsComposedFor(ControlRenderer renderer) => ReferenceEquals(Composition?.Renderer, renderer.IsComposed ? renderer : null);

    private void DropKept()
    {
        var kept = _kept;
        _kept = null;
        (kept?.Value as IDisposable)?.Dispose();
    }

    private sealed record KeptByRenderer(ControlRenderer Renderer, object Value);
}
