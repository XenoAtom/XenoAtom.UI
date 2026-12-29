// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>The window systems for Windows, macOS and Linux. An application names the one that it wants, and only this one is in the program.</summary>
/// <remarks>
/// <code>
/// Application.Run(Desktop.Vulkan, () => new Window("Hello") { Content = "Hello" });
/// </code>
/// </remarks>
public static class Desktop
{
    /// <summary>Creates a window system whose frames are drawn by the GPU, with Vulkan. Each use of the property creates another one.</summary>
    /// <remarks>Without a driver for Vulkan 1.3, <c>Application.Run</c> throws a <see cref="PlatformNotSupportedException"/>.</remarks>
    public static IWindowPlatform Vulkan => new SdlPlatform(new VulkanSurfaces());

    /// <summary>
    /// Creates a window system whose frames are drawn by the CPU, for a computer without a GPU. Each use of the property creates another one.
    /// </summary>
    public static IWindowPlatform Software => new SdlPlatform(new SoftwareSurfaces());
}
