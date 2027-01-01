// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.Versioning;
using Pomme;
using static Pomme.Foundation;
using static Pomme.Metal;
using static Pomme.ObjCRuntime;

namespace XenoAtom.UI.Sdl.Tests;

/// <summary>A pass that the GPU cannot complete: it has more triangles than fit with a depth that has no memory. The tests of XenoAtom.Drawing.Metal have the same.</summary>
[SupportedOSPlatform("macos26.0")]
internal sealed unsafe class FailingPass : IDisposable
{
    private const string Code = """
        #include <metal_stdlib>
        using namespace metal;
        struct Varyings
        {
            float4 position [[position]];
            float4 a, b, c, d;
        };
        vertex Varyings vertexMain(uint id [[vertex_id]])
        {
            uint triangle = id / 3;
            float2 corner = float2(id % 3 == 1, id % 3 == 2) * 0.1;
            float4 position = float4(float2(triangle % 997, triangle % 991) / 500 - 1 + corner, float(triangle % 1000) / 1000, 1);
            return { position, position * 2, position * 3, position * 4, position * 5 };
        }
        fragment float4 fragmentMain(Varyings input [[stage_in]]) { return input.a + input.b * input.c - input.d; }
        """;

    private const int TooManyTriangles = 20_000_000;

    private static bool? s_fails;

    private readonly MTLDeviceProtocol _device;
    private readonly MTLRenderPipelineStateProtocol _pipeline;
    private readonly MTLDepthStencilStateProtocol _depthState;
    private readonly MTLTextureProtocol _color;
    private readonly MTLTextureProtocol _depth;

    /// <summary>Creates the pass, or ends the test if the GPU can complete it.</summary>
    public FailingPass(MTLDeviceProtocol device)
    {
        _device = device;
        using var pool = new AutoreleasePool();
        NSError error = default;
        var library = _device.NewLibraryWithSourceOptionsError(NSString.FromUtf8(System.Text.Encoding.UTF8.GetBytes(Code)), default, &error);
        Assert.AreNotEqual(0, library.Handle);
        var vertex = library.NewFunctionWithName(NSString.FromUtf8("vertexMain"u8));
        var fragment = library.NewFunctionWithName(NSString.FromUtf8("fragmentMain"u8));
        var descriptor = MTLRenderPipelineDescriptor.New();
        descriptor.SetVertexFunction(vertex);
        descriptor.SetFragmentFunction(fragment);
        descriptor.ColorAttachments().ObjectAtIndexedSubscript(0).SetPixelFormat(MTLPixelFormat.MTLPixelFormatRGBA8Unorm);
        descriptor.SetDepthAttachmentPixelFormat(MTLPixelFormat.MTLPixelFormatDepth32Float);
        _pipeline = _device.NewRenderPipelineStateWithDescriptorError(descriptor, &error);
        Assert.AreNotEqual(0, _pipeline.Handle);
        var test = MTLDepthStencilDescriptor.New();
        test.SetDepthCompareFunction(MTLCompareFunction.MTLCompareFunctionLess);
        test.SetDepthWriteEnabled(true);
        _depthState = _device.NewDepthStencilStateWithDescriptor(test);
        foreach (var handle in new[] { test.Handle, descriptor.Handle, vertex.Handle, fragment.Handle, library.Handle })
        {
            objc_release(new(handle));
        }
        _color = CreateTexture(MTLPixelFormat.MTLPixelFormatRGBA8Unorm, MTLStorageMode.MTLStorageModePrivate);
        _depth = CreateTexture(MTLPixelFormat.MTLPixelFormatDepth32Float, MTLStorageMode.MTLStorageModeMemoryless);

        if (!(s_fails ??= Fails()))
        {
            Dispose();
            Assert.Inconclusive("This GPU can draw the pass.");
        }
    }

    public void Record(MTLCommandBufferProtocol commands)
    {
        var pass = MTLRenderPassDescriptor.RenderPassDescriptor();
        var color = pass.ColorAttachments().ObjectAtIndexedSubscript(0).AsMTLRenderPassAttachmentDescriptor;
        color.SetTexture(_color);
        color.SetLoadAction(MTLLoadAction.MTLLoadActionClear);
        color.SetStoreAction(MTLStoreAction.MTLStoreActionStore);
        var depth = pass.DepthAttachment().AsMTLRenderPassAttachmentDescriptor;
        depth.SetTexture(_depth);
        depth.SetLoadAction(MTLLoadAction.MTLLoadActionClear);
        depth.SetStoreAction(MTLStoreAction.MTLStoreActionDontCare);
        var encoder = commands.RenderCommandEncoderWithDescriptor(pass);
        encoder.SetRenderPipelineState(_pipeline);
        encoder.SetDepthStencilState(_depthState);
        encoder.DrawPrimitivesVertexStartVertexCount(MTLPrimitiveType.MTLPrimitiveTypeTriangle, 0, TooManyTriangles * 3);
        encoder.AsMTLCommandEncoderProtocol.EndEncoding();
    }

    /// <summary>Tries the pass on a queue of its own: after two failures, macOS can ignore all that comes from a queue.</summary>
    private bool Fails()
    {
        var queue = _device.NewCommandQueue();
        var commands = queue.CommandBuffer();
        Record(commands);
        commands.Commit();
        commands.WaitUntilCompleted();
        objc_release(new(queue.Handle));
        return commands.Status() == MTLCommandBufferStatus.MTLCommandBufferStatusError;
    }

    public void Dispose()
    {
        foreach (var handle in new[] { _pipeline.Handle, _depthState.Handle, _color.Handle, _depth.Handle })
        {
            objc_release(new(handle));
        }
    }

    private MTLTextureProtocol CreateTexture(MTLPixelFormat format, MTLStorageMode storage)
    {
        var descriptor = MTLTextureDescriptor.Texture2DDescriptorWithPixelFormatWidthHeightMipmapped(format, 1024, 1024, false);
        descriptor.SetUsage(MTLTextureUsage.MTLTextureUsageRenderTarget);
        descriptor.SetStorageMode(storage);
        return _device.NewTextureWithDescriptor(descriptor);
    }
}
