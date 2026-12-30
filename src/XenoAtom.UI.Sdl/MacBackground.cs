// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Sdl;

/// <summary>
/// The background of a window on macOS. A window shows its pictures in a layer, which stretches the last one over a new size. This class keeps it as it is in the upper
/// left corner, and gives the rest of the layer a color.
/// </summary>
internal sealed partial class MacBackground(nint window) : WindowBackground
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    private const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

    // SDL gives this number to each view with a layer for pictures, also to its own one for pictures of the processor.
    private readonly nint _native = SDL.GetPointerProperty(SDL.GetWindowProperties(window), SDL.Props.WindowCocoaWindowPointer, 0);
    private readonly nint _tag = (nint)SDL.GetNumberProperty(SDL.GetWindowProperties(window), "SDL.window.cocoa.metal_view_tag", 0);
    private readonly nint _topLeft = GetConstant("kCAGravityTopLeft");
    private readonly nint _contentView = sel_registerName("contentView");
    private readonly nint _viewWithTag = sel_registerName("viewWithTag:");
    private readonly nint _getLayer = sel_registerName("layer");
    private readonly nint _getGravity = sel_registerName("contentsGravity");
    private readonly nint _setGravity = sel_registerName("setContentsGravity:");
    private readonly nint _setColor = sel_registerName("setBackgroundColor:");
    private nint _color;

    /// <summary>Gets the layer with the pictures, or 0 before the first one.</summary>
    internal nint Layer => Send(Send(Send(_native, _contentView, 0), _viewWithTag, _tag), _getLayer, 0);

    public override void SetColor(ColorRgba8 color)
    {
        var last = _color;
        _color = CGColorCreateSRGB(color.R / 255.0, color.G / 255.0, color.B / 255.0, 1);
        Apply(isNew: true);

        // A layer keeps its color itself.
        CGColorRelease(last);
    }

    public override void OnPresented() => Apply(isNew: false);

    public override void Dispose()
    {
        CGColorRelease(_color);
        _color = 0;
    }

    // A new layer stretches its picture, and MoltenVK lets each layer do it again for a new swapchain.
    private void Apply(bool isNew)
    {
        var pool = objc_autoreleasePoolPush();
        var layer = Layer;
        if (layer != 0 && (isNew || Send(layer, _getGravity, 0) != _topLeft))
        {
            Send(layer, _setColor, _color);
            Send(layer, _setGravity, _topLeft);
        }

        objc_autoreleasePoolPop(pool);
    }

    private static nint GetConstant(string name)
        => Marshal.ReadIntPtr(NativeLibrary.GetExport(NativeLibrary.Load("/System/Library/Frameworks/QuartzCore.framework/QuartzCore"), name));

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjC)]
    private static partial nint objc_autoreleasePoolPush();

    [LibraryImport(ObjC)]
    private static partial void objc_autoreleasePoolPop(nint pool);

    // A method without an argument does not look at the last one.
    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector, nint value);

    [LibraryImport(CoreGraphics)]
    private static partial nint CGColorCreateSRGB(double red, double green, double blue, double alpha);

    [LibraryImport(CoreGraphics)]
    private static partial void CGColorRelease(nint color);
}
