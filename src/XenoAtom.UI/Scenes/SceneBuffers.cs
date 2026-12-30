// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Scenes;

/// <summary>
/// The way of a scene from the UI thread to the window thread. There are four: one that the UI thread fills, one that the window thread draws,
/// one between them, and the one that the user sees until the next one is shown. So nobody waits, and the newest scene wins.
/// </summary>
internal sealed class SceneBuffers
{
    private Scene _middle = new();

    // It takes the place of Front in the ring while Front is the scene that the user sees.
    private Scene? _spare = new();

    public SceneBuffers() => Shown = Front;

    /// <summary>Gets the scene that the UI thread can fill.</summary>
    public Scene Back { get; private set; } = new();

    /// <summary>Gets the scene that the window thread draws.</summary>
    public Scene Front { get; private set; } = new();

    /// <summary>Gets the last scene that the window has shown. It is what the user sees, also while a newer one waits for an image.</summary>
    public Scene Shown { get; private set; }

    /// <summary>Gets whether there is a newer scene than <see cref="Front"/>. Only the window thread uses it.</summary>
    public bool HasNew => Volatile.Read(ref _middle).IsFresh;

    /// <summary>Gives the scene in <see cref="Back"/> to the window thread. Only the UI thread calls this.</summary>
    public void Publish()
    {
        Back.IsFresh = true;
        Back = Interlocked.Exchange(ref _middle, Back);
    }

    /// <summary>Takes the newest scene into <see cref="Front"/>. Only the window thread calls this.</summary>
    /// <returns>Whether there was a new one.</returns>
    public bool TryTake()
    {
        if (!HasNew)
        {
            return false;
        }

        var old = Front;
        if (ReferenceEquals(old, Shown))
        {
            (old, _spare) = (_spare!, null);
        }

        old.IsFresh = false;
        Front = Interlocked.Exchange(ref _middle, old);
        return true;
    }

    /// <summary>The window shows <see cref="Front"/> now. Only the window thread calls this.</summary>
    /// <returns>Whether it is another scene than before.</returns>
    public bool SetShown()
    {
        if (ReferenceEquals(Front, Shown))
        {
            return false;
        }

        (_spare, Shown) = (Shown, Front);
        return true;
    }
}
