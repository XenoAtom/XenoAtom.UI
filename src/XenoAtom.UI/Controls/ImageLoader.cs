// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Controls;

/// <summary>
/// Gets the pixels of an <see cref="Image"/> for the size that it has. It runs after the layout, and before the picture: what is in the cache is seen in the same frame.
/// One load of a file runs at a time, and a new size waits for its end.
/// </summary>
internal sealed class ImageLoader(Image image, Window window) : Run
{
    // How long a size must rest before a picture is drawn for it. Each frame of a window whose edge is pulled comes sooner.
    private static readonly TimeSpan s_rest = TimeSpan.FromMilliseconds(100);

    private string? _path;

    // What the image shows. The run writes the properties of the image, and never reads them.
    private LoadedImage? _loaded;
    private Exception? _error;
    private CancellationTokenSource? _work;

    // Whether the file was looked at since the image has come into the window. One from the cache can be old.
    private bool _isChecked;

    // The path of the file that the app wants again, and not what the cache has.
    private string? _again;

    // The picture with the pixels of its place, and what it was made for.
    private PictureImage? _drawn;
    private (Size32 Size, ImageFit Fit, double Scale) _drawnFor;

    // What waits for the size to rest, with the pixels that it waits for, and whether the next pixels wait for nothing.
    private UITimer? _rest;
    private Size32? _next;
    private bool _isAtOnce;

    public override int Order => Phase.Group.GetOrder(image.Depth);

    public override string ToString() => $"Load {image}";

    /// <summary>Looks at the file again.</summary>
    public void Reload()
    {
        Cancel();
        _again = image.Bind.Path.Peek();
        Show(_loaded, null);
        Invalidate();
    }

    /// <summary>Ends all work. An answer that comes later is thrown away.</summary>
    public void Stop()
    {
        Cancel();
        Show(null, null);
        Show(null);
        Dispose();
    }

    protected override void Execute()
    {
        var path = image.Source is null ? image.Path : null;
        var (fit, scale, size) = (image.Fit, window.Scale, image.Size);
        var room = new SizeF64(size.Width * scale, size.Height * scale);
        Draw(image.Source as PictureImage, fit, scale, size);
        if (path != _path)
        {
            Cancel();
            (_path, _again) = (path, _again == path ? path : null);
            Show(null, null);
        }

        // A load that ends runs this again.
        if (path is null || _work is not null || _error is not null || !image.IsEffectivelyVisible)
        {
            if (_work is not null && !image.IsEffectivelyVisible)
            {
                // Nobody sees it. When it comes back, the load begins again. An answer that was here before this run stays, because its work is done.
                Cancel();
            }

            return;
        }

        var cache = window.Application!.Images;
        if (_loaded is null && cache.Find(path) is { } known)
        {
            Show(known, null);
        }

        if (!_isChecked || _loaded?.IsEnoughFor(fit, room) != true)
        {
            Load(cache, path, fit, room);
        }
    }

    /// <summary>Gives a picture as many pixels as it covers on the screen.</summary>
    private void Draw(PictureImage? source, ImageFit fit, double scale, SizeF64 size)
    {
        if (source is null)
        {
            if (_drawn is not null)
            {
                Show(null);
            }

            return;
        }

        if (!image.IsEffectivelyVisible || size.Width <= 0 || size.Height <= 0)
        {
            // Nothing is drawn for nobody. When it comes back, it is sharp at once.
            EndRest();
            _isAtOnce = true;
            return;
        }

        var pixels = Image.GetPixels(Image.GetSize(fit, new SizeF64(source.Size.Width, source.Size.Height), size), scale);
        var isSame = _drawn is not null && _drawnFor == (source.Size, fit, scale) && Image.IsSamePicture(source, _drawn);
        if (isSame && _drawn!.Size == pixels)
        {
            EndRest();
        }
        else if (isSame && !_isAtOnce)
        {
            // To draw a file with filters can take longer than a frame. What changes without other pixels does not begin the wait again.
            if (_next != pixels)
            {
                _next = pixels;
                _rest ??= new UITimer(s_rest, () =>
                {
                    _isAtOnce = true;
                    Invalidate();
                });
                _rest.Start();
            }
        }
        else
        {
            EndRest();
            _drawnFor = (source.Size, fit, scale);
            Show(source.Size == pixels ? source : new PictureImage(source.Picture, source.Area, pixels) { BlendSpace = source.BlendSpace });
        }

        _isAtOnce = false;
    }

    protected override void OnInvalidated(in RunInvalidation invalidation) => window.Queue.Enqueue(this, invalidation);

    // Like a handler of an event: nobody waits for the end, and an exception that is no fault of the file goes to the application.
    private async void Load(ImageCache cache, string path, ImageFit fit, SizeF64 room)
    {
        using var work = new CancellationTokenSource();
        _work = work;
        LoadedImage? loaded = null;
        Exception? error = null;
        try
        {
            loaded = await cache.LoadAsync(path, fit, room, _again is not null, work.Token);
            if (cache.Answering is { } answering)
            {
                await answering(path);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or BitmapDecodeException or ArgumentException or NotSupportedException or OutOfMemoryException)
        {
            error = exception;
        }
        catch when (ReferenceEquals(_work, work))
        {
            // The application hears of it, and the next change of the image tries again.
            _work = null;
            throw;
        }

        if (!ReferenceEquals(_work, work))
        {
            // The image shows something else now, or has gone.
            return;
        }

        (_work, _isChecked, _again) = (null, true, null);
        Show(loaded, error);
        Invalidate();
    }

    private void Show(LoadedImage? loaded, Exception? error)
    {
        (_loaded, _error) = (loaded, error);
        image.Show(loaded, error);
    }

    private void Show(PictureImage? drawn)
    {
        if (drawn is null)
        {
            EndRest();
        }

        _drawn = drawn;
        image.Show(drawn);
    }

    private void EndRest()
    {
        _rest?.Stop();
        _next = null;
    }

    private void Cancel()
    {
        var work = _work;
        (_work, _isChecked) = (null, false);
        work?.Cancel();
    }
}
