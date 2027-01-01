// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Hosting;

/// <summary>What draws one engine, for a presenter. It has the textures, and knows which frames the GPU has finished. Only the window thread uses it.</summary>
public abstract class SceneSurface
{
    private readonly Queue<(long Frame, Action? Completed, IDisposable? Disposed)> _waiting = new();
    private long _lastFrame;

    /// <summary>Initializes a new instance of the <see cref="SceneSurface"/> class.</summary>
    /// <param name="drawing">The view.</param>
    /// <param name="engine">The engine of the view that is drawn.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    protected SceneSurface(SceneDrawing drawing, SceneEngine engine)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        ArgumentNullException.ThrowIfNull(engine);
        (Drawing, Engine) = (drawing, engine);
    }

    /// <summary>Gets the view.</summary>
    public SceneDrawing Drawing { get; }

    /// <summary>Gets the engine.</summary>
    public SceneEngine Engine { get; }

    /// <summary>Gets whether the device is lost. Then nothing waits for it, and no result of it comes.</summary>
    protected virtual bool IsLost => false;

    /// <summary>Gets the number of the frame that the engine draws now, or has drawn last. The first one is 1.</summary>
    protected long LastFrame => _lastFrame;

    /// <summary>Gets whether the GPU has finished a frame and all before it.</summary>
    /// <param name="frame">The number of the frame.</param>
    /// <returns>Whether it has.</returns>
    protected abstract bool IsCompleted(long frame);

    /// <summary>Waits until the GPU has finished all frames.</summary>
    protected abstract void Wait();

    /// <summary>Frees the textures. The engine has freed its own objects before.</summary>
    protected abstract void ReleaseTargets();

    /// <summary>Gets whether an exception of the engine only says that the device is lost. Then the view has not failed.</summary>
    /// <param name="exception">The exception.</param>
    /// <returns>Whether it does.</returns>
    protected internal virtual bool IsLoss(Exception exception) => false;

    /// <summary>Copies the last image into memory, for a picture that a tool draws. It can wait for the GPU: nobody asks for it while a person only uses the application.</summary>
    /// <returns>The copy, or <see langword="null"/> when there is no image.</returns>
    protected internal virtual Bitmap? Capture() => null;

    /// <summary>Gives the next frame its number.</summary>
    protected void BeginFrame() => _lastFrame++;

    /// <summary>Runs something on the window thread when the GPU has finished the frame that is drawn now.</summary>
    /// <param name="action">What to run. It does not run when the device is lost.</param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is <see langword="null"/>.</exception>
    public void WhenCompleted(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _waiting.Enqueue((_lastFrame, action, null));
        Drawing.Wake();
    }

    /// <summary>Disposes of something when the GPU has finished the frame that is drawn now, and in any case before the device goes.</summary>
    /// <param name="resource">What nobody needs after this frame.</param>
    /// <exception cref="ArgumentNullException"><paramref name="resource"/> is <see langword="null"/>.</exception>
    public void DisposeLater(IDisposable resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        _waiting.Enqueue((_lastFrame, null, resource));
        Drawing.Wake();
    }

    /// <summary>Releases the engine and the textures, and waits for the GPU and for the threads of the engine before it. Who disposes of the device calls it before.</summary>
    public void Release()
    {
        if (!ReferenceEquals(Drawing.Surface, this))
        {
            return;
        }

        Engine.CancelLoads();
        Engine.WaitForLoads();
        if (!IsLost)
        {
            Wait();
        }

        Finish();
    }

    /// <summary>Releases them when nobody uses them any more.</summary>
    /// <returns>Whether they are released.</returns>
    internal bool TryRelease()
    {
        Engine.CancelLoads();
        if (!Engine.HasLoaded || !HasFinished())
        {
            return false;
        }

        Finish();
        return true;

        bool HasFinished()
        {
            try
            {
                return IsLost || IsCompleted(_lastFrame);
            }
            catch (Exception exception) when (IsLoss(exception))
            {
                // It finishes nothing any more.
                return true;
            }
        }
    }

    /// <summary>Runs what has waited for a frame or for another thread.</summary>
    /// <returns>Whether something still waits for the GPU.</returns>
    internal bool RunCompleted()
    {
        try
        {
            if (Engine.RunLoaded(this))
            {
                Drawing.Redraw();
            }

            while (_waiting.TryPeek(out var next) && !IsLost && IsCompleted(next.Frame))
            {
                _waiting.Dequeue();
                next.Completed?.Invoke();
                next.Disposed?.Dispose();
            }
        }
        catch (Exception exception) when (!IsLoss(exception))
        {
            Drawing.Fail(exception);
        }
        catch
        {
            // The next frame finds out that the device is lost, and makes a new one.
            Drawing.Redraw();
        }

        return _waiting.Count > 0 && !IsLost;
    }

    private void Finish()
    {
        // From here on what the engine posts reaches nobody.
        try
        {
            while (_waiting.TryDequeue(out var next))
            {
                if (!IsLost)
                {
                    next.Completed?.Invoke();
                }

                next.Disposed?.Dispose();
            }
        }
        catch (Exception exception)
        {
            Engine.Report(exception);
        }

        // An exception in the middle must not keep the rest.
        while (_waiting.TryDequeue(out var next))
        {
            try
            {
                next.Disposed?.Dispose();
            }
            catch (Exception exception)
            {
                Engine.Report(exception);
            }
        }

        Engine.End();
        Drawing.OnReleased();
        ReleaseTargets();
    }
}
