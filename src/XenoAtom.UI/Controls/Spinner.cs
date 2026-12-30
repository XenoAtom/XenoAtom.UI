// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Shows that something goes on. Use it with a text that says what, and a <see cref="ProgressBar"/> when it takes longer.</summary>
/// <remarks>
/// <code>
/// new If(() => packages.IsLoading, () => new HStack(new Spinner(), "Reading the packages").Spacing(8))
/// </code>
/// It keeps its place, and is seen only an eighth after it has come into the window. So quick work does not make it flash.
/// </remarks>
public sealed partial class Spinner : Control
{
    private Delay? _delay;

    /// <summary>Gets whether it is seen now. It is not in the first moment.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsShown { get; private set; }

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetSpinner(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => (semantics.Role, semantics.States) = (Role.ProgressBar, SemanticStates.Busy);

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        IsShown = false;
        _delay = new Delay(this);
        Window!.Queue.Enqueue(_delay);
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _delay?.Stop();
        _delay = null;
    }

    /// <summary>Begins to wait when the spinner can be seen for the first time. A hidden one has no timer.</summary>
    private sealed class Delay(Spinner spinner) : Run
    {
        private readonly Window _window = spinner.Window!;
        private UITimer? _timer;

        public override int Order => Phase.Group.GetOrder(spinner.Depth);

        public override string ToString() => $"Wait of {spinner}";

        public void Stop()
        {
            _timer?.Stop();
            Dispose();
        }

        protected override void Execute()
        {
            if (_timer is null && spinner.IsEffectivelyVisible)
            {
                _timer = new UITimer(Motion.Eighth.GetDuration(spinner.Scope!.Theme.Tempo), () => spinner.IsShown = true);
                _timer.Start();
            }
        }

        protected override void OnInvalidated(in RunInvalidation invalidation) => _window.Queue.Enqueue(this, invalidation);
    }
}
