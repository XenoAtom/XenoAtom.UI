// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI.Testing;

/// <summary>
/// Looks at each scene of an application, so that a picture of it never shows a secret. When a scene is drawn later, nobody can ask any more what was in the
/// pictures that fade.
/// </summary>
internal sealed class SecretWatch
{
    // It does not keep a window that has closed.
    private readonly ConditionalWeakTable<Window, Seen> _windows = [];

    public SecretWatch(Application application) => application.SceneIsMade += OnSceneMade;

    /// <summary>Gets the bytes that it has allocated itself. They are none of the application.</summary>
    public long AllocatedBytes { get; private set; }

    /// <summary>Gets whether something of a secret can be in the last scene of a window.</summary>
    public bool HasSecret(Window window) => _windows.TryGetValue(window, out var seen) && seen.HasSecret;

    private void OnSceneMade(Window window, Scene scene)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var seen = _windows.GetOrCreateValue(window);
        try
        {
            seen.HasSecret = PictureDrawing.HasSecret(scene, window, ref seen.AroundSecrets);
        }
        catch (Exception)
        {
            // Code of a visual has failed, and the application hears of it when it asks itself.
            seen.HasSecret = true;
        }

        AllocatedBytes += GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private sealed class Seen
    {
        // In a new window nothing leaves yet.
        public HashSet<int> AroundSecrets = [];

        public bool HasSecret { get; set; }
    }
}
