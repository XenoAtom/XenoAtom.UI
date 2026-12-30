// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// What a drag of the system says while it has a loop of its own, as on Windows: SDL hears of no key and no button then. All of it runs on the window thread.
/// </summary>
/// <param name="platform">The platform whose windows go on meanwhile.</param>
internal sealed class SystemDrag(SdlPlatform platform)
{
    private KeyModifiers? _modifiers;

    /// <summary>Gets whether the drag can go on. When the application ends, or a window has failed, the platform has to come back to its own loop.</summary>
    public bool CanGoOn { get; private set; } = true;

    /// <summary>Lets the windows of the application live, and handles what the system drags over them.</summary>
    public void Turn() => CanGoOn &= platform.TurnInDrag();

    /// <summary>Says which keys are down.</summary>
    public void SetModifiers(KeyModifiers modifiers)
    {
        _modifiers = modifiers;
        platform.Drops?.ReadModifiers ??= () => _modifiers;
    }

    /// <summary>The user lets go of it. Only the window below the pointer gets it: the one before hears that it has left.</summary>
    public void Release() => Release(platform.FindWindowBelowPointer());

    /// <summary>The user lets go of it over a window, or over none of the application.</summary>
    internal void Release(SdlWindow? window) => platform.Drops?.ReleasedOver = window;
}
