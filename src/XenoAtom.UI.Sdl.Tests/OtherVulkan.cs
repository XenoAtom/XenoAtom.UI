// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.Drawing;
using XenoAtom.Graphics;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>A device for Vulkan that no window knows, with textures that another device can open.</summary>
internal sealed partial class OtherVulkan : IDisposable
{
    private readonly GraphicsManager _manager = GraphicsManager.Create();
    private readonly GraphicsDevice _device;
    private readonly CommandBuffer _commands;

    /// <exception cref="NotSupportedException">The GPU cannot share textures.</exception>
    public OtherVulkan()
    {
        _device = _manager.GetBestAdapter().CreateDevice(new GraphicsDeviceOptions());
        _commands = _device.CreateCommandBuffer();
        HandleType = OperatingSystem.IsMacOS() ? ExternalMemoryHandleType.IOSurface : OperatingSystem.IsWindows() ? ExternalMemoryHandleType.OpaqueWin32 : ExternalMemoryHandleType.OpaqueFd;
        if (!_device.Adapter.TryGetExternalTextureProperties(Describe(new Size32(64, 64)), HandleType, null, out var properties) || !properties.IsExportable || !properties.IsImportable)
        {
            Dispose();
            throw new NotSupportedException($"This GPU cannot share a texture as {HandleType}.");
        }
    }

    public ExternalMemoryHandleType HandleType { get; }

    public static TextureDescription Describe(Size32 size)
        => TextureDescription.Texture2D((uint)size.Width, (uint)size.Height, 1, 1, PixelFormat.B8_G8_R8_A8_UNorm, TextureUsage.RenderTarget | TextureUsage.Sampled | TextureUsage.TransferSource);

    /// <summary>Makes a texture, and a handle to its memory that <see cref="Close"/> closes.</summary>
    public (Texture Texture, Framebuffer Framebuffer, nint Handle, TextureImportDescription Memory) CreateTexture(Size32 size)
    {
        var texture = _device.CreateExportableTexture(Describe(size), new TextureExportDescription(HandleType));
        var handle = texture.ExportMemory(out var info);
        var memory = HandleType switch
        {
            ExternalMemoryHandleType.IOSurface => TextureImportDescription.FromIOSurface(handle),
            ExternalMemoryHandleType.OpaqueWin32 => TextureImportDescription.FromOpaqueWin32(handle, info),
            _ => TextureImportDescription.FromOpaqueFd(handle, info),
        };
        return (texture, _device.CreateFramebuffer(new FramebufferDescription(null, texture)), handle, memory);
    }

    /// <summary>Fills a texture, and waits until the GPU has done it.</summary>
    public void Fill(Texture texture, Framebuffer framebuffer, (int Red, int Green, int Blue) color)
    {
        _commands.Begin();
        _commands.SetFramebuffer(framebuffer);
        _commands.ClearColorTarget(0, new RgbaFloat(color.Red / 255f, color.Green / 255f, color.Blue / 255f, 1));
        _commands.End();
        _device.Submit(new SubmitDescription
        {
            CommandBuffers = [_commands],
            AcquiredTextures = [new ExternalTextureTransfer(texture, ExternalTextureState.Discarded)],
            ReleasedTextures = [new ExternalTextureTransfer(texture, new ExternalTextureState(TextureLayout.General, ExternalTextureOwner.External))],
        }).Wait();
    }

    public void Close(nint handle)
    {
        switch (HandleType)
        {
            case ExternalMemoryHandleType.IOSurface:
                CFRelease(handle);
                break;
            case ExternalMemoryHandleType.OpaqueWin32:
                CloseHandle(handle);
                break;
            default:
                _ = CloseFile((int)handle);
                break;
        }
    }

    public void Dispose()
    {
        _commands.Dispose();
        _device.Dispose();
        _manager.Dispose();
    }

    [LibraryImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
    private static partial void CFRelease(nint value);

    [LibraryImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    [LibraryImport("libc", EntryPoint = "close")]
    private static partial int CloseFile(int file);
}
