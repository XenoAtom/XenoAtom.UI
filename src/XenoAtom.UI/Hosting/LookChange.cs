// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Hosting;

/// <summary>
/// Lets the last frame before another theme or skin fade on top of the new ones, so that the window goes from one to the other. Only the window thread uses it, and
/// pictures for tools never have it.
/// </summary>
internal sealed class LookChange
{
    private PictureRecorder? _old;
    private Color _oldBackground;
    private SizeF64 _size;
    private double _scale;
    private long _version;
    private MotionCurve _opacity;

    // The end of the last change, whether it was seen or not.
    private TimeSpan _end = TimeSpan.MinValue;

    // Whether the user has seen the last frame, and a frame of the fade. A window can refuse one.
    private bool _isShown;
    private bool _isFadeShown;

    // Whether the last frame has an older look in it. It would come along into the next fade, and the one before it too.
    private bool _isMixed;

    /// <summary>Gets whether the old look is still seen at a time.</summary>
    public bool IsSeen(TimeSpan time) => _old is not null && time < _opacity.End;

    /// <summary>The user does not see the last frame any more.</summary>
    public void Forget() => (_old, _size) = (null, default);

    /// <summary>The user sees the frame that was drawn last.</summary>
    public void MarkShown() => (_isShown, _isFadeShown) = (true, true);

    /// <summary>Called before a scene is drawn.</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="frame">The last frame. When it fades from here on, the caller gets another recorder.</param>
    /// <param name="start">When the fade begins.</param>
    /// <param name="background">What was behind the last frame.</param>
    public void Begin(Scene scene, ref PictureRecorder frame, TimeSpan start, Color background)
    {
        var (size, scale) = (scene.Metrics.Size, scene.Metrics.Scale);
        var isSame = _size == size && _scale == scale;
        if (!isSame || (_version != scene.Look.Version && scene.Look.Duration == TimeSpan.Zero))
        {
            // The old frame would stand at a wrong place, or what is in it. Two texts over each other cannot be read.
            _old = null;
        }

        if (_version != scene.Look.Version)
        {
            // Somebody who moves a slider for the color gets each one at once. With a fade for each, the frames would hold all colors from before.
            if (isSame && scene.Look.Duration > TimeSpan.Zero && start >= _end && _isShown && !_isMixed)
            {
                (_old, frame) = (frame, new PictureRecorder());
                (_oldBackground, _isFadeShown) = (background, false);
            }

            _end = start + scene.Look.Duration;
        }

        if (_old is not null && !_isFadeShown)
        {
            // It begins with the first frame that the user sees.
            _opacity = MotionCurve.Linear(1 - WindowMotions.FirstStep, 0, start, scene.Look.Duration);
            _end = start + scene.Look.Duration;
        }

        (_version, _size, _scale, _isShown) = (scene.Look.Version, size, scale, false);
    }

    /// <summary>Draws what is left of the old look on top of a frame.</summary>
    /// <returns>Whether there is less of it in the next frame.</returns>
    public bool DrawTo(PictureRecorder frame, TimeSpan time)
    {
        _isMixed = IsSeen(time);
        if (!_isMixed)
        {
            _old = null;
            return false;
        }

        using (frame.Layer(_opacity.GetPoint(time).Position))
        {
            if (_oldBackground.A > 0)
            {
                frame.FillRect(RectF64.FromSize(0, 0, _size.Width, _size.Height), _oldBackground);
            }

            frame.Draw(_old!, Matrix3x2F64.Identity);
        }

        return true;
    }
}
