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
    private SeenRun? _seen;
    private UITimer? _timer;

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
        _seen = new SeenRun(this, OnSeen).Start();
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _timer?.Stop();
        _seen?.Dispose();
        (_seen, _timer) = (null, null);
    }

    // It waits only once. Later it is there as soon as it is seen again.
    private void OnSeen(bool isSeen)
    {
        if (!isSeen)
        {
            _timer?.Stop();
        }
        else if (!Bind.IsShown.Peek())
        {
            _timer ??= new UITimer(Motion.Eighth.GetDuration(Scope!.Theme.Tempo), () => IsShown = true);
            _timer.Start();
        }
    }
}
