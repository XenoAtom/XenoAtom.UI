// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Scenes;

/// <summary>
/// The way of a scene from the UI thread to the window thread. There are three: one that the UI thread fills, one that the window thread draws,
/// and one between them. So nobody waits, and the newest scene wins.
/// </summary>
internal sealed class SceneBuffers
{
    private Scene _middle = new();

    /// <summary>Gets the scene that the UI thread can fill.</summary>
    public Scene Back { get; private set; } = new();

    /// <summary>Gets the scene that the window thread draws.</summary>
    public Scene Front { get; private set; } = new();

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
        if (!Volatile.Read(ref _middle).IsFresh)
        {
            return false;
        }

        Front.IsFresh = false;
        Front = Interlocked.Exchange(ref _middle, Front);
        return true;
    }
}
