// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using XenoAtom.Drawing.Vulkan;
using XenoAtom.Graphics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Gpu;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Vulkan;

/// <summary>What all engines with Vulkan need: it knows what our GPU has finished, and reads an image back.</summary>
internal abstract class VulkanEngineSurface : GpuSceneSurface
{
    // What a renderer without this device draws, such as the one for the picture of a tool.
    private static readonly Bitmap s_gray = new(new Size32(1, 1), BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, [0x80, 0x80, 0x80, 0xFF]);
    private static readonly Bitmap s_nothing = new(new Size32(1, 1), BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight, new byte[4]);

    // The frames that the GPU may not have finished.
    private readonly Queue<(long Frame, SubmissionToken Token)> _submitted = new();
    private CommandBuffer? _commands;
    private GraphicsDeviceLostException? _loss;
    private bool _isLost;

    protected VulkanEngineSurface(VulkanGraphics graphics, SceneDrawing drawing, SceneEngine engine) : base(graphics, drawing, engine) => graphics.Scenes.Add(this);

    /// <summary>Gets the commands of a frame.</summary>
    protected CommandBuffer Commands => _commands ??= Graphics.Device.CreateCommandBuffer();

    /// <inheritdoc/>
    protected override bool IsLost => _isLost;

    /// <inheritdoc/>
    public override bool NeedsImage => _isLost || Drawing.NeedsFrame;

    /// <summary>Tells the presenter that the device is lost, when that was found between two frames.</summary>
    protected void CheckLoss()
    {
        if (_loss is { } loss)
        {
            ExceptionDispatchInfo.Throw(loss);
        }
    }

    /// <inheritdoc/>
    public override void OnLost()
    {
        Wait();
        _isLost = true;
    }

    /// <summary>Makes what the window draws of a texture.</summary>
    protected static TextureImage CreateImage(Texture texture, bool isOpaque) => new(texture, isOpaque ? BitmapAlpha.Opaque : BitmapAlpha.PremultipliedLinear)
    {
        UsesExplicitInvalidation = true,
        Fallback = isOpaque ? s_gray : s_nothing,
    };

    /// <summary>Notes the commands of the frame that the GPU has got.</summary>
    protected void OnSubmitted(SubmissionToken token)
    {
        Forget();
        _submitted.Enqueue((LastFrame, token));
    }

    // Takes the frames away that the GPU has finished.
    private void Forget()
    {
        while (_submitted.TryPeek(out var first) && first.Token.IsCompleted)
        {
            _submitted.Dequeue();
        }
    }

    /// <inheritdoc/>
    protected override bool IsCompleted(long frame)
    {
        try
        {
            Forget();
        }
        catch (GraphicsDeviceLostException exception)
        {
            (_isLost, _loss) = (true, exception);
            Drawing.Present();
            return false;
        }

        // A frame that an exception has ended was never submitted.
        return !_submitted.TryPeek(out var first) || first.Frame > frame;
    }

    /// <inheritdoc/>
    protected override void Wait()
    {
        try
        {
            foreach (var (_, token) in _submitted)
            {
                token.Wait();
            }

            _submitted.Clear();
        }
        catch (GraphicsDeviceLostException)
        {
            _isLost = true;
        }
    }

    /// <inheritdoc/>
    protected override bool IsLoss(Exception exception) => exception is GraphicsDeviceLostException;

    /// <summary>Copies an image into memory.</summary>
    protected Bitmap Capture(Texture texture, BitmapAlpha alpha)
    {
        var device = Graphics.Device;
        var (bitmapFormat, pixelSize) = texture.Format switch
        {
            PixelFormat.B8_G8_R8_A8_UNorm_SRgb => (BitmapFormat.Bgra8Srgb, 4),
            PixelFormat.R8_G8_B8_A8_UNorm_SRgb => (BitmapFormat.Rgba8Srgb, 4),
            _ => (BitmapFormat.RgbaF16Linear, 8),
        };
        var (width, height) = ((int)texture.Width, (int)texture.Height);
        using var copy = device.CreateTexture(TextureDescription.Texture2D((uint)width, (uint)height, 1, 1, texture.Format, TextureUsage.Staging));
        using var commands = device.CreateCommandBuffer();
        commands.Begin();
        commands.CopyTexture(texture, copy);
        commands.End();
        device.Submit(commands).Wait();
        var mapped = device.Map(copy, MapMode.Read, 0);
        try
        {
            var stride = (int)mapped.RowPitch;
            var pixels = new byte[(stride * (height - 1)) + (width * pixelSize)];
            Marshal.Copy(mapped.Data, pixels, 0, pixels.Length);
            return new Bitmap(new Size32(width, height), bitmapFormat, alpha, pixels, stride);
        }
        finally
        {
            device.Unmap(copy, 0);
        }
    }

    /// <inheritdoc/>
    protected override void ReleaseTargets()
    {
        Graphics.Scenes.Remove(this);
        _submitted.Clear();
        _commands?.Dispose();
        _commands = null;
    }
}
