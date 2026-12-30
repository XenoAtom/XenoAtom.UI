// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>What the user has chosen for all applications, beside dark or light colors, which SDL knows. Each system has its own.</summary>
internal abstract class NativeSettings : IDisposable
{
    /// <summary>Starts to listen to the system on which the program runs. It is called before the start of SDL, so that a slow answer is there in time.</summary>
    /// <param name="changed">Hears of a change, from any thread. Then <see cref="Read"/> has the new settings.</param>
    /// <returns>The settings, or <see langword="null"/> when nothing can be known.</returns>
    public static NativeSettings? Start(Action changed)
        => OperatingSystem.IsMacOS() ? new MacSettings(changed)
        : OperatingSystem.IsWindows() ? new WindowsSettings(changed)
        : OperatingSystem.IsLinux() ? PortalSettings.Start(changed)
        : null;

    /// <summary>Gets the settings of now. It is called on the window thread, and after the start of SDL.</summary>
    public abstract SystemSettings Read();

    public abstract void Dispose();
}
