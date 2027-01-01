// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Studio;

/// <summary>What the shaders read once for an image. Both languages have the same layout.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct StudioFrameUniforms
{
    public Matrix4x4 ViewProjection;
    public Matrix4x4 LightViewProjection;

    /// <summary>Where the camera is.</summary>
    public Vector4 Eye;

    /// <summary>Where the light comes from.</summary>
    public Vector4 Light;

    /// <summary>The color behind the objects, in linear light, and 1 when it is a dark one.</summary>
    public Vector4 Background;

    /// <summary>The color of the line around an object.</summary>
    public Vector4 Accent;

    /// <summary>Whether there are lines on the floor, whether there are shadows, how many objects there are, and the width of the line around one.</summary>
    public Vector4 Options;

    /// <summary>The size of the image.</summary>
    public Vector4 Size;

    /// <summary>A ball around each object, which takes light from what is near it.</summary>
    public Balls Spheres;

    [InlineArray(StudioState.MaxObjects)]
    internal struct Balls
    {
        private Vector4 _first;
    }

    /// <param name="state">What the image shows.</param>
    /// <param name="size">The size of the image, in pixels.</param>
    /// <param name="scale">How many pixels are in a unit of the window.</param>
    /// <param name="isInverted">Whether y goes down in what a vertex shader gives, as with Vulkan.</param>
    public static StudioFrameUniforms Create(in StudioState state, Size32 size, double scale, bool isInverted)
    {
        var background = state.Background.ToLinear();
        var light = state.LightDirection;
        var result = new StudioFrameUniforms
        {
            ViewProjection = state.Camera.GetViewProjection((double)size.Width / size.Height),
            LightViewProjection = Matrix4x4.CreateLookAt(light * 14, Vector3.Zero, Vector3.UnitY) * Matrix4x4.CreateOrthographic(13, 13, 2, 26),
            Eye = new Vector4(state.Camera.Eye, 1),
            Light = new Vector4(light, 0),
            Background = background with { W = Vector4.Dot(background, new Vector4(.2126f, .7152f, .0722f, 0)) < .2f ? 1 : 0 },
            Accent = state.Accent.ToLinear(),
            Options = new Vector4(state.HasGrid ? 1 : 0, state.HasShadows ? 1 : 0, state.Objects.Length, (float)(2.5 * scale)),
            Size = new Vector4(size.Width, size.Height, 0, 0),
        };
        if (isInverted)
        {
            var flip = Matrix4x4.CreateScale(1, -1, 1);
            (result.ViewProjection, result.LightViewProjection) = (result.ViewProjection * flip, result.LightViewProjection * flip);
        }

        for (var i = 0; i < state.Objects.Length; i++)
        {
            result.Spheres[i] = new Vector4(state.Objects[i].Center, state.Objects[i].Radius);
        }

        return result;
    }
}

/// <summary>What the shaders read for each object.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct StudioObjectUniforms
{
    public const float Floor = 1, Line = 2;

    public Matrix4x4 World;

    /// <summary>The color in linear light, and how dull it is.</summary>
    public Vector4 Color;

    /// <summary>How much of a metal it is, what is drawn (an object, <see cref="Floor"/> or <see cref="Line"/>), and the index of the object.</summary>
    public Vector4 Material;

    public static StudioObjectUniforms CreateFloor() => new() { World = Matrix4x4.Identity, Material = new Vector4(0, Floor, -1, 0) };

    public static StudioObjectUniforms Create(StudioObject item, int index, double turned) => new()
    {
        World = item.GetWorld(turned),
        Color = item.Color.ToLinear() with { W = (float)Math.Clamp(item.Roughness, .08, 1) },
        Material = new Vector4((float)item.Metal, 0, index, 0),
    };
}

/// <summary>Counts images and time for a <see cref="StudioReport"/>, about twice in a second.</summary>
internal sealed class StudioMeter
{
    private const double Interval = .5;

    private long _start;
    private long _begin;
    private int _images;
    private double _milliseconds;
    private Size32 _size;

    /// <summary>Gets how many images there were in all.</summary>
    public int Count { get; private set; }

    public void Begin() => _begin = System.Diagnostics.Stopwatch.GetTimestamp();

    /// <param name="size">The size of the image. A new one is told at once.</param>
    /// <returns>The images in a second and the milliseconds for one, when it is time for a report.</returns>
    public (double ImagesPerSecond, double Milliseconds)? End(Size32 size)
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        _milliseconds += System.Diagnostics.Stopwatch.GetElapsedTime(_begin, now).TotalMilliseconds;
        _images++;
        Count++;
        var seconds = System.Diagnostics.Stopwatch.GetElapsedTime(_start, now).TotalSeconds;
        if (_size == size && seconds < Interval)
        {
            return null;
        }

        // After a pause the time says nothing about the speed.
        var result = (Count == 1 || seconds > 2 * Interval ? 0 : _images / seconds, _milliseconds / _images);
        (_start, _images, _milliseconds, _size) = (now, 0, 0, size);
        return result;
    }
}
