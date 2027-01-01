// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.Versioning;
using Pomme;
using XenoAtom.Graphics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Metal;
using XenoAtom.UI.Sdl.Tests;
using XenoAtom.UI.Vulkan;
using static Pomme.CoreGraphics;
using static Pomme.Metal;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>A thread that draws for an engine, as one of a game does.</summary>
internal sealed class SceneWorker : IDisposable
{
    private readonly BlockingCollection<Action> _work = [];
    private readonly Thread _thread;
    private readonly Action<Exception> _failed;

    public SceneWorker(Action<Exception> failed)
    {
        _failed = failed;
        _thread = new Thread(Run) { IsBackground = true, Name = "Engine" };
        _thread.Start();
    }

    public void Post(Action action) => _work.Add(action);

    public void Dispose()
    {
        _work.CompleteAdding();
        _thread.Join();
    }

    private void Run()
    {
        foreach (var action in _work.GetConsumingEnumerable())
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                _failed(exception);
            }
        }
    }
}

/// <summary>Direct3D 11 in a window that Vulkan draws.</summary>
[SupportedOSPlatform("windows")]
internal sealed class Direct3DFeed(Action<(int, int, int)> finished) : VulkanSceneFeed<(int Red, int Green, int Blue), Direct3DFeed.Image>
{
    private Direct3D? _direct3D;
    private SceneWorker? _worker;

    protected override void Create(GraphicsDevice device)
    {
        _direct3D = new Direct3D(device.Adapter.DeviceLuid ?? throw new CheckFailedException("The GPU of the window has no number for Direct3D."));
        _worker = new SceneWorker(Fail);
    }

    protected override Image CreateImage(Size32 size) => new(size, _direct3D!.CreateTexture(size));

    protected override void BeginRender(VulkanFeedFrame<Image> frame)
    {
        var (color, direct3D) = (State, _direct3D!);
        _worker!.Post(() =>
        {
            direct3D.Fill(frame.Image.Theirs.Target, color);
            EndRender(frame);
            finished(color);
        });
    }

    protected override void Release()
    {
        _worker?.Dispose();
        _direct3D?.Dispose();
        (_worker, _direct3D) = (null, null);
    }

    internal sealed class Image(Size32 size, (nint Texture, nint Target, nint Handle) theirs) : VulkanSceneImage(size, PixelFormat.B8_G8_R8_A8_UNorm, TextureImportDescription.FromD3D11Texture(theirs.Handle))
    {
        public (nint Texture, nint Target, nint Handle) Theirs => theirs;

        protected override void Release() => Direct3D.Close(theirs);
    }
}

/// <summary>Another device for Vulkan in a window that Vulkan draws.</summary>
internal sealed class OtherVulkanFeed(OtherVulkan other, Action<(int, int, int)> finished) : VulkanSceneFeed<(int Red, int Green, int Blue), OtherVulkanFeed.Image>
{
    private SceneWorker? _worker;

    protected override void Create(GraphicsDevice device) => _worker = new SceneWorker(Fail);

    protected override Image CreateImage(Size32 size) => new(other, size, other.CreateTexture(size));

    protected override void BeginRender(VulkanFeedFrame<Image> frame)
    {
        var color = State;
        _worker!.Post(() =>
        {
            other.Fill(frame.Image.Theirs.Texture, frame.Image.Theirs.Framebuffer, color);
            EndRender(frame);
            finished(color);
        });
    }

    protected override void Release() => _worker?.Dispose();

    internal sealed class Image(OtherVulkan other, Size32 size, (Texture Texture, Framebuffer Framebuffer, nint Handle, TextureImportDescription Memory) theirs) : VulkanSceneImage(OtherVulkan.Describe(size), theirs.Memory)
    {
        public (Texture Texture, Framebuffer Framebuffer, nint Handle, TextureImportDescription Memory) Theirs => theirs;

        protected override void Release()
        {
            theirs.Framebuffer.Dispose();
            theirs.Texture.Dispose();
            other.Close(theirs.Handle);
        }
    }
}

/// <summary>A device for Vulkan in a window that Metal draws. They share a surface of macOS.</summary>
[SupportedOSPlatform("macOS26.0")]
internal sealed class VulkanInMetalFeed(OtherVulkan other, Action<(int, int, int)> finished) : MetalSceneFeed<(int Red, int Green, int Blue), VulkanInMetalFeed.Image>
{
    private SceneWorker? _worker;

    protected override void Create(MTLDeviceProtocol device) => _worker = new SceneWorker(Fail);

    protected override Image CreateImage(Size32 size) => new(other, size, other.CreateTexture(size));

    protected override void BeginRender(MetalFeedFrame<Image> frame)
    {
        var color = State;
        _worker!.Post(() =>
        {
            other.Fill(frame.Image.Theirs.Texture, frame.Image.Theirs.Framebuffer, color);
            EndRender(frame);
            finished(color);
        });
    }

    protected override void Release() => _worker?.Dispose();

    internal sealed class Image(OtherVulkan other, Size32 size, (Texture Texture, Framebuffer Framebuffer, nint Handle, TextureImportDescription Memory) theirs)
        : MetalSceneImage(new IOSurfaceRef(theirs.Handle), size, MTLPixelFormat.MTLPixelFormatBGRA8Unorm)
    {
        public (Texture Texture, Framebuffer Framebuffer, nint Handle, TextureImportDescription Memory) Theirs => theirs;

        protected override void Release()
        {
            theirs.Framebuffer.Dispose();
            theirs.Texture.Dispose();
            other.Close(theirs.Handle);
        }
    }
}
