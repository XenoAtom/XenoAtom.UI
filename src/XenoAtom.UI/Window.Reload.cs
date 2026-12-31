// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI;

public partial class Window
{
    /// <summary>
    /// Comes into the place of a window that is open, with its size, its state and its side on the window thread. The other one is open too, until
    /// somebody calls its <see cref="Leave"/>.
    /// </summary>
    /// <remarks>It is laid out and recorded at once. When something of this fails, this window is closed, and the other one is as before.</remarks>
    internal void OpenInPlaceOf(Window old)
    {
        var view = old.View!;

        // The window thread knows the numbers of the scenes and of what moves.
        SceneNumber = old.SceneNumber;
        Motions.GoOnFrom(old.Motions);
        Frames = old.Frames;

        // What the system knows. The new window tells it what is different.
        _request = old._request;
        (_wantedState, _isHidden) = (old._wantedState, old._isHidden);
        ShownState = old.Bind.ShownState.Peek();
        // The popups of the old window close with it.
        (PointerPosition, _pointerView) = ReferenceEquals(old._pointerView, view) ? (old.PointerPosition, view) : (null, null);
        IsFocusVisible = old.IsFocusVisible;
        Open(old.Application!, view);
        try
        {
            // What fails in the first frame of a window has to fail here. The system tells the size of a window some time after it has opened.
            _ = GetNewRequest();
            Resize(view.MetricsVersion != 0 ? view.Metrics : new WindowMetrics(_request.Size, default, 1));
            Frames?.BeginUpdate();
            _begun = CanFrame ? Frames : null;
            Queue.Flush();
        }
        catch
        {
            Leave();
            throw;
        }

        InvalidateScene();
    }

    /// <summary>The other window is no longer the one of the application. From here on nothing can fail.</summary>
    internal void TakePlaceOf(Window old)
    {
        View!.Window = this;
        EndCompositionOf(old);
        TakeKeysFrom(old);
        Motions.TakeFrom(old.Motions, SceneNumber + 1);
        if (_wantedState != old._wantedState)
        {
            View.SetState(_wantedState);
        }

        if (!ReferenceEquals(Frames, old.Frames))
        {
            // Code in this window has ended the log, or begun another one.
            (Frames, _begun) = (old.Frames, null);
        }

        Application?.Frames?.Replace(old, this);
    }

    /// <summary>Gives this window to another owner, which has the place of the one before.</summary>
    internal void ChangeOwner(Window? owner) => _owner = owner;
}
