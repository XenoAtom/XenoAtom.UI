// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using Pomme;
using XenoAtom.UI.Metal;
using static Pomme.Foundation;
using static Pomme.Metal;
using static Pomme.ObjCRuntime;

namespace Studio;

/// <summary>Draws the studio with Metal, called directly.</summary>
/// <param name="onReport">Gets what the engine has measured, on the UI thread.</param>
[SupportedOSPlatform("macOS26.0")]
public sealed unsafe class MetalStudio(Action<StudioReport>? onReport) : MetalSceneEngine<StudioState>
{
    private readonly StudioMeter _meter = new();
    private string _name = "";
    private Resources? _resources;

    /// <inheritdoc/>
    protected override void Create(MetalSceneDevice device)
    {
        _name = device.Device.Name().ToString();

        // The window goes on while another thread compiles the shaders and makes the meshes.
        Load(_ => new Resources(device), resources => _resources = resources);
    }

    /// <inheritdoc/>
    protected override void Render(MetalSceneFrame frame)
    {
        _meter.Begin();
        var state = State;
        var background = state.Background.ToLinear();
        var clear = new MTLClearColor { red = background.X, green = background.Y, blue = background.Z, alpha = 1 };
        if (_resources is not { } resources)
        {
            frame.BeginPass(clear, 1);
            return;
        }

        var uniforms = StudioFrameUniforms.Create(state, frame.Size, frame.Scale, isInverted: false);
        var (triangles, turned) = (0, frame.Time.TotalSeconds * .5);
        if (state.HasShadows)
        {
            // First the depth of each object as the light sees it.
            var shadow = frame.Commands.RenderCommandEncoderWithDescriptor(resources.ShadowPass);
            Begin(shadow, resources.ShadowPipeline);
            for (var i = 0; i < state.Objects.Length; i++)
            {
                Draw(shadow, resources.Mesh[state.Objects[i].Shape], StudioObjectUniforms.Create(state.Objects[i], i, turned));
            }

            shadow.AsMTLCommandEncoderProtocol.EndEncoding();
        }

        // The window ends this pass.
        var encoder = frame.BeginPass(clear, 1);
        Begin(encoder, resources.Pipeline);
        encoder.SetFragmentTextureAtIndex(resources.Shadows, 0);
        encoder.SetCullMode(MTLCullMode.MTLCullModeBack);
        for (var i = 0; i < state.Objects.Length; i++)
        {
            Draw(encoder, resources.Mesh[state.Objects[i].Shape], StudioObjectUniforms.Create(state.Objects[i], i, turned));
        }

        Draw(encoder, resources.Mesh.Floor, StudioObjectUniforms.CreateFloor());
        if (state.Selected >= 0)
        {
            var selected = StudioObjectUniforms.Create(state.Objects[state.Selected], state.Selected, turned);
            selected.Material.Y = StudioObjectUniforms.Line;
            encoder.SetCullMode(MTLCullMode.MTLCullModeFront);
            Draw(encoder, resources.Mesh[state.Objects[state.Selected].Shape], selected);
        }

        if (_meter.End(frame.Size) is { } measured && onReport is not null)
        {
            Report(new StudioReport(_name, _meter.Count, measured.ImagesPerSecond, measured.Milliseconds, triangles, frame.Size, resources.Samples));
        }

        void Begin(MTLRenderCommandEncoderProtocol pass, MTLRenderPipelineStateProtocol pipeline)
        {
            pass.SetRenderPipelineState(pipeline);
            pass.SetDepthStencilState(resources.Depth);
            pass.SetFrontFacingWinding(MTLWinding.MTLWindingCounterClockwise);
            var values = uniforms;
            pass.SetVertexBytesLengthAtIndex(&values, (nuint)sizeof(StudioFrameUniforms), 0);
            pass.SetFragmentBytesLengthAtIndex(&values, (nuint)sizeof(StudioFrameUniforms), 0);
            pass.SetVertexBufferOffsetAtIndex(resources.Vertices, 0, 2);
        }

        void Draw(MTLRenderCommandEncoderProtocol pass, StudioPart part, StudioObjectUniforms item)
        {
            pass.SetVertexBytesLengthAtIndex(&item, (nuint)sizeof(StudioObjectUniforms), 1);
            pass.SetFragmentBytesLengthAtIndex(&item, (nuint)sizeof(StudioObjectUniforms), 1);
            pass.DrawIndexedPrimitivesIndexCountIndexTypeIndexBufferIndexBufferOffsetInstanceCountBaseVertexBaseInstance(
                MTLPrimitiveType.MTLPrimitiveTypeTriangle, (nuint)part.IndexCount, MTLIndexType.MTLIndexTypeUInt32, resources.Indices, (nuint)part.FirstIndex * 4, 1, part.FirstVertex, 0);
            triangles += part.IndexCount / 3;
        }
    }

    /// <inheritdoc/>
    protected override void Release()
    {
        _resources?.Dispose();
        _resources = null;
    }

    private void Report(StudioReport report) => Post(() => onReport!(report));

    /// <summary>What the engine has on the GPU.</summary>
    private sealed class Resources : IDisposable
    {
        private const int ShadowSize = 2048;

        // Each object of Metal is released once.
        private readonly List<nint> _all = [];

        public Resources(MetalSceneDevice target)
        {
            using var pool = new AutoreleasePool();
            var device = target.Device;
            Samples = target.SampleCount;
            try
            {
                Vertices = CreateBuffer(Mesh.Vertices);
                Indices = CreateBuffer(Mesh.Indices);

                var texture = MTLTextureDescriptor.Texture2DDescriptorWithPixelFormatWidthHeightMipmapped(MTLPixelFormat.MTLPixelFormatDepth32Float, ShadowSize, ShadowSize, false);
                texture.SetUsage(MTLTextureUsage.MTLTextureUsageShaderRead | MTLTextureUsage.MTLTextureUsageRenderTarget);
                texture.SetStorageMode(MTLStorageMode.MTLStorageModePrivate);
                Shadows = device.NewTextureWithDescriptor(texture);
                Keep(Shadows.Handle, "the shadows");
                ShadowPass = MTLRenderPassDescriptor.New();
                Keep(ShadowPass.Handle, "the shadows");
                var depth = ShadowPass.DepthAttachment().AsMTLRenderPassAttachmentDescriptor;
                depth.SetTexture(Shadows);
                depth.SetLoadAction(MTLLoadAction.MTLLoadActionClear);
                depth.SetStoreAction(MTLStoreAction.MTLStoreActionStore);

                var test = MTLDepthStencilDescriptor.New();
                Keep(test.Handle, "the depth");
                test.SetDepthCompareFunction(MTLCompareFunction.MTLCompareFunctionLessEqual);
                test.SetDepthWriteEnabled(true);
                Depth = device.NewDepthStencilStateWithDescriptor(test);
                Keep(Depth.Handle, "the depth");

                NSError error = default;
                var library = device.NewLibraryWithSourceOptionsError(NSString.FromString(ReadCode()), default, &error);
                Keep(library.Handle, "the shaders", error);
                var vertex = GetFunction("studioVertex");
                Pipeline = CreatePipeline(vertex, GetFunction("studioFragment"), target.SampleCount);
                ShadowPipeline = CreatePipeline(GetFunction("studioShadowVertex"), default, 1);

                MTLFunctionProtocol GetFunction(string name)
                {
                    var function = library.NewFunctionWithName(NSString.FromString(name));
                    Keep(function.Handle, name);
                    return function;
                }
            }
            catch
            {
                Dispose();
                throw;
            }

            MTLBufferProtocol CreateBuffer<T>(ReadOnlySpan<T> values) where T : unmanaged
            {
                fixed (T* pointer = values)
                {
                    var buffer = device.NewBufferWithBytesLengthOptions(pointer, (nuint)(values.Length * sizeof(T)), MTLResourceOptions.MTLResourceStorageModeShared);
                    Keep(buffer.Handle, "the meshes");
                    return buffer;
                }
            }

            MTLRenderPipelineStateProtocol CreatePipeline(MTLFunctionProtocol vertex, MTLFunctionProtocol fragment, int samples)
            {
                var description = MTLRenderPipelineDescriptor.New();
                Keep(description.Handle, "a pipeline");
                description.SetVertexFunction(vertex);
                if (fragment.Handle != 0)
                {
                    description.SetFragmentFunction(fragment);
                    description.ColorAttachments().ObjectAtIndexedSubscript(0).SetPixelFormat(target.ColorFormat);
                }

                description.SetDepthAttachmentPixelFormat(MTLPixelFormat.MTLPixelFormatDepth32Float);
                description.SetRasterSampleCount((nuint)samples);
                NSError error = default;
                var pipeline = device.NewRenderPipelineStateWithDescriptorError(description, &error);
                Keep(pipeline.Handle, "a pipeline", error);
                return pipeline;
            }
        }

        public StudioMesh Mesh { get; } = new();

        public int Samples { get; }

        public MTLBufferProtocol Vertices { get; }

        public MTLBufferProtocol Indices { get; }

        public MTLTextureProtocol Shadows { get; }

        public MTLRenderPassDescriptor ShadowPass { get; }

        public MTLDepthStencilStateProtocol Depth { get; }

        public MTLRenderPipelineStateProtocol Pipeline { get; }

        public MTLRenderPipelineStateProtocol ShadowPipeline { get; }

        public void Dispose()
        {
            foreach (var handle in _all)
            {
                objc_release(new ObjCObject(handle));
            }

            _all.Clear();
        }

        private static string ReadCode()
        {
            using var reader = new StreamReader(typeof(MetalStudio).Assembly.GetManifestResourceStream("Studio.metal")!);
            return reader.ReadToEnd();
        }

        private void Keep(nint handle, string what, NSError error = default)
        {
            if (handle == 0)
            {
                throw new InvalidOperationException($"Metal could not make {what}: {(error.Handle == 0 ? "there is no memory" : error.LocalizedDescription().ToString())}");
            }

            _all.Add(handle);
        }
    }
}
