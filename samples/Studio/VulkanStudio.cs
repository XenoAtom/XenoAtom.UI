// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.Graphics;
using XenoAtom.UI.Vulkan;

namespace Studio;

/// <summary>Draws the studio with XenoAtom.Graphics, which uses Vulkan.</summary>
/// <param name="onReport">Gets what the engine has measured, on the UI thread.</param>
public sealed class VulkanStudio(Action<StudioReport>? onReport) : VulkanSceneEngine<StudioState>
{
    private readonly StudioMeter _meter = new();
    private GraphicsDevice? _device;
    private Resources? _resources;

    /// <inheritdoc/>
    protected override void Create(VulkanSceneDevice device)
    {
        _device = device.Device;

        // The window goes on while another thread makes the pipelines and the meshes.
        Load(_ => new Resources(device), resources => _resources = resources);
    }

    /// <inheritdoc/>
    protected override void Render(VulkanSceneFrame frame)
    {
        _meter.Begin();
        var state = State;
        var commands = frame.Commands;
        var background = state.Background.ToLinear();
        var clear = new RgbaFloat(background.X, background.Y, background.Z, 1);
        if (_resources is not { } resources)
        {
            commands.ClearColorTarget(0, clear);
            return;
        }

        var uniforms = commands.WriteTransient(StudioFrameUniforms.Create(state, frame.Size, frame.Scale, _device!.IsClipSpaceYInverted));
        var (triangles, turned) = (0, frame.Time.TotalSeconds * .5);
        commands.SetVertexBuffer(0, resources.Vertices);
        commands.SetIndexBuffer(resources.Indices, IndexFormat.UInt32);
        if (state.HasShadows)
        {
            // First the depth of each object as the light sees it.
            commands.SetFramebuffer(resources.ShadowTarget);
            commands.SetFullViewports();
            commands.SetFullScissorRects();
            commands.ClearDepthStencil(1);
            commands.SetPipeline(resources.ShadowPipeline);
            for (var i = 0; i < state.Objects.Length; i++)
            {
                DrawShadow(i);
            }

            commands.SetFramebuffer(frame.Framebuffer);
            commands.SetFullViewports();
            commands.SetFullScissorRects();
            commands.ClearDepthStencil(1);
        }

        commands.ClearColorTarget(0, clear);
        commands.SetPipeline(resources.Pipeline);
        for (var i = 0; i < state.Objects.Length; i++)
        {
            Draw(resources.Mesh[state.Objects[i].Shape], StudioObjectUniforms.Create(state.Objects[i], i, turned));
        }

        Draw(resources.Mesh.Floor, StudioObjectUniforms.CreateFloor());
        if (state.Selected >= 0)
        {
            var selected = StudioObjectUniforms.Create(state.Objects[state.Selected], state.Selected, turned);
            selected.Material.Y = StudioObjectUniforms.Line;
            commands.SetPipeline(resources.LinePipeline);
            Draw(resources.Mesh[state.Objects[state.Selected].Shape], selected);
        }

        if (_meter.End(frame.Size) is { } measured && onReport is not null)
        {
            Report(new StudioReport(_device.Adapter.DeviceName, _meter.Count, measured.ImagesPerSecond, measured.Milliseconds, triangles, frame.Size, resources.Samples));
        }

        void Draw(StudioPart part, in StudioObjectUniforms item)
        {
            commands.SetGraphicsResources(0, uniforms, commands.WriteTransient(item), resources.Shadows, resources.Compare);
            DrawPart(part);
        }

        void DrawShadow(int i)
        {
            commands.SetGraphicsResources(0, uniforms, commands.WriteTransient(StudioObjectUniforms.Create(state.Objects[i], i, turned)));
            DrawPart(resources.Mesh[state.Objects[i].Shape]);
        }

        void DrawPart(StudioPart part)
        {
            commands.DrawIndexed((uint)part.IndexCount, 1, (uint)part.FirstIndex, part.FirstVertex, 0);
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
        private const uint ShadowSize = 2048;

        private readonly List<IDisposable> _all = [];

        public Resources(VulkanSceneDevice target)
        {
            var device = target.Device;
            try
            {
                Samples = 1 << (int)target.Output.SampleCount;
                Vertices = CreateBuffer(Mesh.Vertices, BufferUsage.VertexBuffer);
                Indices = CreateBuffer(Mesh.Indices, BufferUsage.IndexBuffer);
                Shadows = Add(device.CreateTexture(TextureDescription.Texture2D(ShadowSize, ShadowSize, 1, 1, PixelFormat.R32_Float, TextureUsage.DepthStencil | TextureUsage.Sampled)));
                ShadowTarget = Add(device.CreateFramebuffer(new FramebufferDescription(Shadows)));
                Compare = Add(device.CreateSampler(new SamplerDescription(SamplerAddressMode.Clamp, SamplerAddressMode.Clamp, SamplerAddressMode.Clamp, SamplerFilter.MinLinear_MagLinear_MipPoint, ComparisonKind.LessEqual, 0, 0, 0, 0, SamplerBorderColor.OpaqueWhite)));

                var vertex = CreateShader(ShaderStages.Vertex, CompiledShaders.Studio_vert);
                var shadow = CreateShader(ShaderStages.Vertex, CompiledShaders.StudioShadow_vert);
                var fragment = CreateShader(ShaderStages.Fragment, CompiledShaders.Studio_frag);
                var frame = new ResourceLayoutElementDescription("Frame", ResourceKind.UniformBuffer, ShaderStages.Vertex | ShaderStages.Fragment);
                var item = new ResourceLayoutElementDescription("Object", ResourceKind.UniformBuffer, ShaderStages.Vertex | ShaderStages.Fragment);
                var layout = Add(device.CreateResourceLayout(new ResourceLayoutDescription(
                    frame,
                    item,
                    new ResourceLayoutElementDescription("shadows", ResourceKind.TextureReadOnly, ShaderStages.Fragment),
                    new ResourceLayoutElementDescription("compare", ResourceKind.Sampler, ShaderStages.Fragment))));
                var shadowLayout = Add(device.CreateResourceLayout(new ResourceLayoutDescription(frame, item)));

                Pipeline = CreatePipeline([vertex, fragment], layout, target.Output, FaceCullMode.Back);
                LinePipeline = CreatePipeline([vertex, fragment], layout, target.Output, FaceCullMode.Front);
                ShadowPipeline = CreatePipeline([shadow], shadowLayout, ShadowTarget.OutputDescription, FaceCullMode.None);
            }
            catch
            {
                Dispose();
                throw;
            }

            DeviceBuffer CreateBuffer<T>(ReadOnlySpan<T> values, BufferUsage usage) where T : unmanaged
            {
                var buffer = Add(device.CreateBuffer(new BufferDescription((uint)(values.Length * Unsafe.SizeOf<T>()), usage)));
                device.UpdateBuffer(buffer, 0, values);
                return buffer;
            }

            Shader CreateShader(ShaderStages stage, ReadOnlySpan<byte> code) => Add(device.CreateShader(new ShaderDescription(stage, code)));

            Pipeline CreatePipeline(Shader[] shaders, ResourceLayout layout, OutputDescription output, FaceCullMode culling) => Add(device.CreateGraphicsPipeline(new GraphicsPipelineDescription(
                output.ColorAttachments.Length == 0 ? BlendStateDescription.Empty : BlendStateDescription.SingleOverrideBlend,
                DepthStencilStateDescription.DepthOnlyLessEqual,
                new RasterizerStateDescription(culling, PolygonFillMode.Solid, FrontFace.CounterClockwise, depthClipEnabled: true, scissorTestEnabled: false),
                PrimitiveTopology.TriangleList,
                new ShaderSetDescription([new VertexLayoutDescription((uint)Unsafe.SizeOf<StudioVertex>(), 0, new("Position", VertexElementFormat.Float3), new("Normal", VertexElementFormat.Float3))], shaders),
                layout,
                output)));
        }

        public StudioMesh Mesh { get; } = new();

        public int Samples { get; }

        public DeviceBuffer Vertices { get; }

        public DeviceBuffer Indices { get; }

        public Texture Shadows { get; }

        public Framebuffer ShadowTarget { get; }

        public Sampler Compare { get; }

        public Pipeline Pipeline { get; }

        public Pipeline LinePipeline { get; }

        public Pipeline ShadowPipeline { get; }

        public void Dispose()
        {
            for (var i = _all.Count - 1; i >= 0; i--)
            {
                _all[i].Dispose();
            }

            _all.Clear();
        }

        private T Add<T>(T resource) where T : IDisposable
        {
            _all.Add(resource);
            return resource;
        }
    }
}
