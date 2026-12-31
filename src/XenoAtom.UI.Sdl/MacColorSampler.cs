// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>The pipette of macOS, a <c>NSColorSampler</c>. AppKit shows it on the window thread, and no call takes it away again.</summary>
/// <param name="requests">What waits for the window thread.</param>
[SupportedOSPlatform("macos")]
internal sealed partial class MacColorSampler(WindowThreadRequests requests) : IPlatformColorSampler
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    private const int IsGlobal = 1 << 28, HasSignature = 1 << 30;

    // Who waits for the color. There is only one pipette, and AppKit gives a second one that begins meanwhile the same color. Only the window thread uses it.
    private static readonly List<TaskCompletionSource<Color?>> s_waiting = [];
    private static unsafe Block* s_block;

    public ValueTask<bool> CanPickAsync(CancellationToken cancellationToken = default) => new(true);

    public async ValueTask<Color?> PickAsync(CancellationToken cancellationToken = default)
    {
        // AppKit does not say that the application ends while the pipette is there.
        using var end = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, requests.Closing);
        var answer = new TaskCompletionSource<Color?>(TaskCreationOptions.RunContinuationsAsynchronously);
        await requests.Ask(() => Show(answer), cancellationToken).ConfigureAwait(false);
        return await answer.Task.WaitAsync(end.Token).ConfigureAwait(false);
    }

    /// <summary>Gives a color to AppKit's way back, as the pipette does. A test uses it, because the pipette needs a person.</summary>
    /// <param name="components">The parts of the color in the color space Display P3, or none for a person who cancels.</param>
    internal static unsafe Color? Answer(params ReadOnlySpan<double> components)
    {
        // AppKit is there when SDL has a window, but not in a test.
        NativeLibrary.Load("/System/Library/Frameworks/AppKit.framework/AppKit");
        var answer = new TaskCompletionSource<Color?>();
        s_waiting.Add(answer);
        var pool = objc_autoreleasePoolPush();
        try
        {
            var color = components is [var red, var green, var blue]
                ? Send(objc_getClass("NSColor"), sel_registerName("colorWithDisplayP3Red:green:blue:alpha:"), red, green, blue, 1) : 0;
            var block = GetBlock();
            block->Invoke(block, color);
        }
        finally
        {
            objc_autoreleasePoolPop(pool);
        }

        return answer.Task.GetAwaiter().GetResult();
    }

    private static unsafe bool Show(TaskCompletionSource<Color?> answer)
    {
        var pool = objc_autoreleasePoolPush();
        try
        {
            var sampler = Send(objc_getClass("NSColorSampler"), sel_registerName("new"));
            if (sampler == 0)
            {
                throw new IOException("macOS has no pipette.");
            }

            s_waiting.Add(answer);
            Send(sampler, sel_registerName("showSamplerWithSelectionHandler:"), (nint)GetBlock());

            // AppKit holds it until the person has chosen.
            Send(sampler, sel_registerName("release"));
            return true;
        }
        finally
        {
            objc_autoreleasePoolPop(pool);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnChosen(Block* block, nint color)
    {
        // Nothing that comes after can throw: the continuations run on another thread.
        var value = Read(color);
        foreach (var answer in s_waiting)
        {
            answer.TrySetResult(value);
        }

        s_waiting.Clear();
    }

    /// <summary>Gets the nearest color of sRGB. The one of the pipette has the color space of the display.</summary>
    private static unsafe Color? Read(nint color)
    {
        if (color == 0)
        {
            return null;
        }

        var space = Send(objc_getClass("NSColorSpace"), sel_registerName("sRGBColorSpace"));
        var converted = Send(color, sel_registerName("colorUsingColorSpace:"), space);
        if (converted == 0)
        {
            return null;
        }

        double red, green, blue, alpha;
        Send(converted, sel_registerName("getRed:green:blue:alpha:"), &red, &green, &blue, &alpha);
        return Color.FromSrgb(ToByte(red), ToByte(green), ToByte(blue));

        static byte ToByte(double value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);
    }

    /// <summary>Gets the function for AppKit as Objective-C wants it. It captures nothing, so there is one for all, and it is never freed.</summary>
    private static unsafe Block* GetBlock()
    {
        if (s_block is null)
        {
            var layout = (BlockLayout*)NativeMemory.AllocZeroed((nuint)sizeof(BlockLayout));
            layout->Size = (nuint)sizeof(Block);
            layout->Signature = Marshal.StringToCoTaskMemUTF8("v16@?0@\"NSColor\"8");
            var block = (Block*)NativeMemory.AllocZeroed((nuint)sizeof(Block));
            block->Class = NativeLibrary.GetExport(NativeLibrary.Load("/usr/lib/libSystem.B.dylib"), "_NSConcreteGlobalBlock");
            block->Flags = IsGlobal | HasSignature;
            block->Invoke = &OnChosen;
            block->Layout = layout;
            s_block = block;
        }

        return s_block;
    }

    /// <summary>A block, as the runtime of Objective-C defines it.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct Block
    {
        public nint Class;
        public int Flags;
        public int Reserved;
        public delegate* unmanaged[Cdecl]<Block*, nint, void> Invoke;
        public BlockLayout* Layout;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlockLayout
    {
        public nuint Reserved;
        public nuint Size;
        public nint Signature;
    }

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport(ObjC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjC)]
    private static partial nint objc_autoreleasePoolPush();

    [LibraryImport(ObjC)]
    private static partial void objc_autoreleasePoolPop(nint pool);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector, nint value);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector, double red, double green, double blue, double alpha);

    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static unsafe partial void Send(nint target, nint selector, double* red, double* green, double* blue, double* alpha);
}
