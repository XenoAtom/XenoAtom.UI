// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.CommandLine;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Metal;
using XenoAtom.UI.Sdl;

namespace XenoAtom.UI.Tools;

internal static class RendererPlatform
{
    /// <summary>Creates the window system that draws with this renderer.</summary>
    /// <exception cref="CommandOptionException">This is <see cref="RendererKind.Metal"/>, and this computer has none.</exception>
    public static IWindowPlatform CreatePlatform(this RendererKind renderer) => renderer switch
    {
        RendererKind.Metal => MetalGraphics.IsSupported ? Desktop.Metal : throw new CommandOptionException("Metal needs a Mac with Apple silicon and macOS 26.", "renderer"),
        RendererKind.Vulkan => Desktop.Vulkan,
        RendererKind.Software => Desktop.Software,
        _ => Desktop.Default,
    };
}
