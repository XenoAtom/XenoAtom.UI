// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.CommandLine;
using XenoAtom.Drawing.Metal;
using XenoAtom.Graphics;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Metal;
using XenoAtom.UI.Tools;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>What draws the windows of the checks. Without an argument it is the GPU as <see cref="Desktop.Default"/> uses it on this computer.</summary>
internal static class Renderers
{
    // The apps that a check starts get it too.
    private const string VulkanVariable = "XENOATOM_UI_CHECKS_VULKAN";

    /// <summary>Gets whether the GPU draws with Metal, and not with Vulkan.</summary>
    public static bool IsMetal => MetalGraphics.IsSupported && Environment.GetEnvironmentVariable(VulkanVariable) is null;

    /// <summary>Takes Vulkan also on a Mac that has Metal, when somebody asks for it.</summary>
    /// <exception cref="CommandOptionException">Somebody asks for Metal, and this computer has none.</exception>
    public static void Use(RendererKind renderer)
    {
        if (renderer == RendererKind.Vulkan)
        {
            Environment.SetEnvironmentVariable(VulkanVariable, "1");
        }
        else if (renderer == RendererKind.Metal && !MetalGraphics.IsSupported)
        {
            throw new CommandOptionException("Metal needs a Mac with Apple silicon and macOS 26.", "renderer");
        }
    }

    public static IWindowPlatform Create(bool isSoftware) => isSoftware ? Desktop.Software : IsMetal ? Desktop.Metal : Desktop.Vulkan;

    /// <summary>Creates what draws with the GPU. A driver for Vulkan that draws with the CPU is good enough.</summary>
    public static WindowSurfaces CreateGpu() => MetalGraphics.IsSupported && IsMetal ? new MetalSurfaces() : new VulkanSurfaces(acceptsCpu: true);

    /// <summary>Creates what the loss of the device throws.</summary>
    public static Exception CreateLoss() => MetalGraphics.IsSupported && IsMetal ? new MetalDeviceLostException("The check has taken the GPU away.") : new GraphicsDeviceLostException();
}
