// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Gpu;

/// <summary>An engine with a device of its own, without the types of its state and its images.</summary>
internal interface IGpuSceneFeed : IGpuSceneEngine
{
    /// <summary>Gets whether its images hide what is behind them.</summary>
    bool IsOpaque { get; }

    /// <summary>Sets where the images go that the engine has finished, or <see langword="null"/> when nobody takes them any more.</summary>
    GpuFeed? Feed { set; }

    void Create(GpuGraphics graphics);

    GpuFeedImage CreateImage(Size32 size);

    void BeginRender(GpuFeedImage image);
}

/// <summary>What draws such an engine, as its <see cref="GpuFeed"/> needs it.</summary>
internal interface IGpuFeedSurface
{
    /// <summary>Opens an image of the engine with our device.</summary>
    void Open(GpuFeedImage image);

    /// <summary>Copies an image of the engine into the one that the window shows. The GPU has finished with it at the end of the frame.</summary>
    ImageSource Copy(GpuFeedImage image);

    /// <summary>Closes what <see cref="Open"/> has opened.</summary>
    void Close(GpuFeedImage image);
}

/// <summary>An image that the GPU of the engine and ours use in turns.</summary>
internal sealed class GpuFeedImage(object image, Size32 size, Action release)
{
    /// <summary>Gets the object of the application.</summary>
    public object Image => image;

    public Size32 Size => size;

    /// <summary>Gets or sets what the engine is asked for.</summary>
    public (double Scale, TimeSpan Time, TimeSpan Elapsed) Request { get; set; }

    /// <summary>Gets or sets whether nobody uses it. Only the window thread asks.</summary>
    public bool IsFree { get; set; }

    /// <summary>Gets or sets what runs when our GPU has copied it.</summary>
    public Action? Copied { get; set; }

    /// <summary>Gets or sets the feed that has it.</summary>
    public GpuFeed? Feed { get; set; }

    /// <summary>Releases what the application has made for it.</summary>
    public void Release() => release();
}

/// <summary>
/// The images that go around between an engine with a device of its own and a window. The engine has at most one of them, and gives it back when its GPU has finished. So no GPU waits for the other one,
/// and an engine that never finishes stops nobody.
/// </summary>
internal sealed class GpuFeed(GpuSceneSurface surface, IGpuFeedSurface images, IGpuSceneFeed engine)
{
    // One that the engine draws, one that is copied, and one for a GPU that is behind.
    private const int MaxCount = 3;

    private readonly Lock _lock = new();
    private readonly List<GpuFeedImage> _all = [];

    // Also used by the threads of the engine
    private GpuFeedImage? _drawn;
    private GpuFeedImage? _finished;
    private Exception? _error;

    private bool _isCreated;

    /// <summary>Gets whether there is an image to show or to ask for.</summary>
    /// <param name="isNeeded">Whether the last image is not the right one.</param>
    public bool HasWork(bool isNeeded)
    {
        lock (_lock)
        {
            if (_finished is not null || _error is not null)
            {
                return true;
            }

            if (!isNeeded || _drawn is not null)
            {
                return false;
            }
        }

        return _all.Count < MaxCount || _all.Exists(static image => image.IsFree);
    }

    /// <summary>Shows the image that the engine has finished, and asks for the next one when it is needed.</summary>
    /// <param name="isLost">Whether the GPU could not copy the last one.</param>
    public void Draw(bool isLost)
    {
        var drawing = surface.Drawing;
        if (!_isCreated)
        {
            // Also when only a part of it is made, Release comes.
            _isCreated = true;
            engine.Feed = this;
            engine.Create(surface.Graphics);
        }

        GpuFeedImage? finished;
        lock (_lock)
        {
            if (_error is { } error)
            {
                _error = null;
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error);
            }

            (finished, _finished) = (_finished, null);
        }

        if (finished is not null)
        {
            var image = images.Copy(finished);
            surface.WhenCompleted(finished.Copied!);
            drawing.Show(image);
        }

        if ((drawing.NeedsFrame || isLost) && Rent(drawing.Size) is { } next)
        {
            next.IsFree = false;
            next.Request = (drawing.Scale, drawing.Time, drawing.Elapsed);
            lock (_lock)
            {
                _drawn = next;
            }

            drawing.Postpone();
            engine.BeginRender(next);
        }
    }

    /// <summary>Takes an image that the engine has finished. Any thread can call it.</summary>
    /// <returns>Whether it can still be shown.</returns>
    public bool End(GpuFeedImage image)
    {
        if (!ReferenceEquals(image.Feed, this))
        {
            return false;
        }

        lock (_lock)
        {
            if (!ReferenceEquals(_drawn, image))
            {
                throw new InvalidOperationException("The image was not begun, or has ended already.");
            }

            (_drawn, _finished) = (null, image);
        }

        surface.Drawing.Present();
        return true;
    }

    /// <summary>Takes an exception of a thread of the engine.</summary>
    public void Fail(Exception exception)
    {
        lock (_lock)
        {
            _error ??= exception;
        }

        surface.Drawing.Present();
    }

    /// <summary>Releases all images, after the engine.</summary>
    public void Release()
    {
        engine.Feed = null;
        foreach (var image in _all)
        {
            Release(image);
        }

        _all.Clear();
    }

    private GpuFeedImage? Rent(Size32 size)
    {
        lock (_lock)
        {
            if (_drawn is not null)
            {
                return null;
            }
        }

        ReleaseOthers(size);
        if (_all.Find(static image => image.IsFree) is { } free)
        {
            return free;
        }

        return _all.Count < MaxCount ? Add(size) : null;
    }

    private GpuFeedImage Add(Size32 size)
    {
        var image = engine.CreateImage(size);
        if (image.Feed is not null)
        {
            throw new InvalidOperationException("Each image is another object: the last ones can still be in use.");
        }

        // From here on it is released in any case.
        image.Feed = this;
        _all.Add(image);
        if (image.Size != size)
        {
            throw new InvalidOperationException($"The image has {image.Size.Width} × {image.Size.Height} pixels, and {size.Width} × {size.Height} are needed.");
        }

        images.Open(image);
        image.Copied = () =>
        {
            image.IsFree = true;
            ReleaseOthers(surface.Drawing.Size);
            if (surface.Drawing.NeedsFrame)
            {
                // It may have waited for a free one.
                surface.Drawing.Present();
            }
        };
        return image;
    }

    // Those that have another size are of no use any more.
    private void ReleaseOthers(Size32 size)
    {
        for (var i = _all.Count - 1; i >= 0; i--)
        {
            if (_all[i] is { IsFree: true } image && image.Size != size)
            {
                _all.RemoveAt(i);
                Release(image);
            }
        }
    }

    private void Release(GpuFeedImage image)
    {
        image.Feed = null;
        images.Close(image);
        try
        {
            image.Release();
        }
        catch (Exception exception)
        {
            surface.Drawing.Fail(exception);
        }
    }
}
