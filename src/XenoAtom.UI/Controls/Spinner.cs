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
/// It is as high as a line of text. Set <see cref="Visual.Width"/> or <see cref="Visual.Height"/> for a larger one. It keeps its place, and is seen only an eighth after it has come into the window. So quick work does not make it flash.
/// </remarks>
public sealed partial class Spinner : Control
{
    private SeenRun? _seen;
    private UITimer? _timer;

    // How long its loop took the last time, and when one began.
    private TimeSpan _period;
    private TimeSpan _start;

    /// <summary>
    /// Gets or sets how it looks: one of <see cref="SpinnerLooks"/>, a <see cref="SpinnerLook"/> of the application, or a renderer that draws freely. This one counts first, then the nearest
    /// <c>Use</c>, then the skin. By default <see langword="null"/>: what is around it decides.
    /// </summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial ControlRenderer<Spinner>? Look { get; set; }

    /// <summary>
    /// Gets or sets the color. By default the look decides, which takes <see cref="ThemeColor.Signal"/>. On a surface with a color of its own for texts, such as the main button of a dialog, it has
    /// the color of the text.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial ThemeColor Color { get; set; }

    /// <summary>Gets or sets how fast it is: 2 takes half of the time, and 0 stands still. <see cref="MotionSettings.Speed"/> counts too. By default 1.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Speed { get; set; } = 1;

    /// <summary>Gets whether it is seen now. It is not in the first moment.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsShown { get; private set; }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetSpinner(this);
    }

    /// <inheritdoc/>
    internal override ControlRenderer? OwnLook => Look;

    /// <summary>Gets when a loop begins. After a change of the speed it goes on from the place where it is, and otherwise all are in step.</summary>
    internal TimeSpan GetStart(LoopPicture picture, double speed)
    {
        var period = picture.GetPeriod(Speed * speed);
        if (_period != period && _period > TimeSpan.Zero && period > TimeSpan.Zero)
        {
            var now = Hosting.ApplicationInfo.GetTime(SystemWindow!.Application!.TimeProvider);
            _start = now - (LoopPainter.GetPart(now, _start, _period) * period);
        }

        _period = period > TimeSpan.Zero ? period : _period;
        return _start;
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
            _timer ??= new UITimer(Motion.Eighth.Duration, () => IsShown = true);
            _timer.Start();
        }
    }
}
