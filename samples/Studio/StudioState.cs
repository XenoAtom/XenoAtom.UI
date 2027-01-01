// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Numerics;

namespace Studio;

/// <summary>The form of an object.</summary>
public enum StudioShape
{
    Sphere,
    Cube,
    Ring,
    Knot,
    Cone,
}

/// <summary>An object of the scene, which stands on the floor.</summary>
/// <param name="Name">What people call it.</param>
/// <param name="Shape">Its form.</param>
/// <param name="X">Its place, from left to right.</param>
/// <param name="Z">Its place, from back to front.</param>
/// <param name="Color">Its color.</param>
/// <param name="Size">Its height.</param>
/// <param name="Turn">How far it is turned, in degrees.</param>
/// <param name="Roughness">How dull it is: 0 is a mirror and 1 is chalk.</param>
/// <param name="Metal">How much of a metal it is, from 0 to 1.</param>
public sealed record StudioObject(string Name, StudioShape Shape, double X, double Z, Color Color, double Size, double Turn, double Roughness, double Metal)
{
    /// <summary>Gets the middle of the object.</summary>
    public Vector3 Center => new((float)X, (float)(Size / 2), (float)Z);

    /// <summary>Gets the radius of a ball that has about the same size as the object.</summary>
    public float Radius => (float)(Size * .5);

    /// <summary>Gets what places the mesh of the shape, whose height is 1, in the scene.</summary>
    /// <param name="turned">How far it has turned by itself, in radians.</param>
    public Matrix4x4 GetWorld(double turned)
    {
        // A knot and a ring show more when they lean.
        var lean = Shape is StudioShape.Knot or StudioShape.Ring ? Matrix4x4.CreateRotationX(MathF.PI / 2) : Matrix4x4.Identity;
        return lean * Matrix4x4.CreateScale((float)Size) * Matrix4x4.CreateRotationY((float)(double.DegreesToRadians(Turn) + turned)) * Matrix4x4.CreateTranslation(Center);
    }
}

/// <summary>From where the scene is seen.</summary>
/// <param name="Yaw">The angle around the scene, in radians. With 0 the camera is in front.</param>
/// <param name="Pitch">The angle above the floor, in radians.</param>
/// <param name="Distance">How far it is from what it looks at.</param>
/// <param name="Target">What it looks at.</param>
public readonly record struct StudioCamera(double Yaw, double Pitch, double Distance, Vector3 Target)
{
    private const float FieldOfView = .6f;

    /// <summary>Gets where the camera is.</summary>
    public Vector3 Eye
    {
        get
        {
            var (sinYaw, cosYaw) = Math.SinCos(Yaw);
            var (sinPitch, cosPitch) = Math.SinCos(Pitch);
            return Target + (new Vector3((float)(sinYaw * cosPitch), (float)sinPitch, (float)(cosYaw * cosPitch)) * (float)Distance);
        }
    }

    /// <summary>Gets what places a point of the scene in the image: from -1 to 1, with y up, and the depth from 0 to 1.</summary>
    /// <param name="aspect">The width of the image divided by its height.</param>
    public Matrix4x4 GetViewProjection(double aspect)
    {
        // A narrow image sees as much from left to right as a wide one.
        var height = aspect < 1.4 ? 2 * Math.Atan(Math.Tan(FieldOfView / 2) * 1.4 / aspect) : FieldOfView;
        return Matrix4x4.CreateLookAt(Eye, Target, Vector3.UnitY) * Matrix4x4.CreatePerspectiveFieldOfView((float)height, (float)aspect, .1f, 100);
    }

    /// <summary>Turns the camera around what it looks at. It stays above the floor.</summary>
    public StudioCamera Orbit(double yaw, double pitch) => this with { Yaw = Yaw + yaw, Pitch = Math.Clamp(Pitch + pitch, .04, 1.5) };

    /// <summary>Moves the camera nearer with a factor below 1.</summary>
    public StudioCamera Zoom(double factor) => this with { Distance = Math.Clamp(Distance * factor, 2.5, 18) };

    /// <summary>Moves the camera and what it looks at, in parts of the height of the image.</summary>
    public StudioCamera Pan(double x, double y)
    {
        var right = new Vector3((float)Math.Cos(Yaw), 0, (float)-Math.Sin(Yaw));
        var up = Vector3.Cross(Vector3.Normalize(Eye - Target), right);
        var size = (float)(2 * Math.Tan(FieldOfView / 2) * Distance);
        var target = Target - (right * (float)x * size) + (up * (float)y * size);
        return this with { Target = new(Math.Clamp(target.X, -5, 5), Math.Clamp(target.Y, 0, 3), Math.Clamp(target.Z, -5, 5)) };
    }

    /// <summary>Gets a camera on the way to another one.</summary>
    public StudioCamera MoveTo(StudioCamera other, double amount)
        => new(double.Lerp(Yaw, other.Yaw, amount), double.Lerp(Pitch, other.Pitch, amount), double.Lerp(Distance, other.Distance, amount), Vector3.Lerp(Target, other.Target, (float)amount));
}

/// <summary>All that the image shows. It never changes: the app makes another one, and the window thread reads the last one without a lock.</summary>
/// <param name="Objects">The objects, at most <see cref="MaxObjects"/>.</param>
/// <param name="Selected">The object with the line around it, or -1.</param>
/// <param name="Camera">From where it is seen.</param>
/// <param name="Light">From where the light comes, in degrees around the scene.</param>
/// <param name="HasGrid">Whether the floor has lines.</param>
/// <param name="HasShadows">Whether the objects throw a shadow.</param>
/// <param name="Background">The color behind the objects, and of the floor.</param>
/// <param name="Accent">The color of the line around the selected object.</param>
public readonly record struct StudioState(ImmutableArray<StudioObject> Objects, int Selected, StudioCamera Camera, double Light, bool HasGrid, bool HasShadows, Color Background, Color Accent)
{
    public const int MaxObjects = 8;

    /// <summary>Gets the camera with which the scene opens.</summary>
    public static StudioCamera Start { get; } = new(-.42, .36, 8.4, new Vector3(0, .6f, 0));

    /// <summary>Gets the objects with which the scene opens.</summary>
    public static ImmutableArray<StudioObject> Items { get; } =
    [
        new("Copper knot", StudioShape.Knot, 0, 0, Color.FromSrgb(0xE8, 0x8B, 0x5A), 2.1, 15, .24, 1),
        new("Glazed ball", StudioShape.Sphere, -2.15, .55, Color.FromSrgb(0x0E, 0x9C, 0x93), 1.5, 0, .14, 0),
        new("Soft cube", StudioShape.Cube, 2.1, -.35, Color.FromSrgb(0x6C, 0x5C, 0xE0), 1.35, 24, .5, 0),
        new("Chalk cone", StudioShape.Cone, 1.15, 1.9, Color.FromSrgb(0xF2, 0xB2, 0x2E), 1.15, 0, .8, 0),
        new("Coral ring", StudioShape.Ring, -1.3, -2.1, Color.FromSrgb(0xEE, 0x5D, 0x6C), 1.7, -20, .35, 0),
        new("Steel pearl", StudioShape.Sphere, -.7, 1.95, Color.FromSrgb(0xD8, 0xDC, 0xE2), .7, 0, .12, 1),
    ];

    /// <summary>Gets where the light comes from.</summary>
    public Vector3 LightDirection
    {
        get
        {
            var (sin, cos) = Math.SinCos(double.DegreesToRadians(Light));
            return Vector3.Normalize(new Vector3((float)sin, 1.35f, (float)cos));
        }
    }

    /// <summary>Finds the object that is seen at a point.</summary>
    /// <param name="aspect">The width of the image divided by its height.</param>
    /// <param name="x">From 0 at the left to 1 at the right.</param>
    /// <param name="y">From 0 at the top to 1 at the bottom.</param>
    /// <returns>Its index, or -1.</returns>
    public int Find(double aspect, double x, double y)
    {
        Matrix4x4.Invert(Camera.GetViewProjection(aspect), out var back);
        var far = Vector4.Transform(new Vector4((float)((2 * x) - 1), (float)(1 - (2 * y)), 1, 1), back);
        var eye = Camera.Eye;
        var ray = Vector3.Normalize((new Vector3(far.X, far.Y, far.Z) / far.W) - eye);
        var (found, nearest) = (-1, float.MaxValue);
        for (var i = 0; i < Objects.Length; i++)
        {
            var (center, radius) = (Objects[i].Center - eye, Objects[i].Radius * 1.05f);
            var along = Vector3.Dot(center, ray);
            var aside = center.LengthSquared() - (along * along);
            if (along > 0 && along < nearest && aside <= radius * radius)
            {
                (found, nearest) = (i, along);
            }
        }

        return found;
    }

    /// <summary>Gets where a point of the scene is in the image, from 0 to 1 in each direction.</summary>
    /// <returns>The place, or <see langword="null"/> when it is behind the camera.</returns>
    public (double X, double Y)? Project(Vector3 point, double aspect)
    {
        var place = Vector4.Transform(new Vector4(point, 1), Camera.GetViewProjection(aspect));
        return place.W > .01f ? ((1 + (place.X / place.W)) / 2, (1 - (place.Y / place.W)) / 2) : null;
    }
}

/// <summary>What an engine has measured since its last report.</summary>
/// <param name="Device">The name of the GPU.</param>
/// <param name="Images">How many images it has drawn since the view has opened.</param>
/// <param name="ImagesPerSecond">How many of them in the last second, while the scene moves.</param>
/// <param name="Milliseconds">How long the thread of the windows has worked for an image.</param>
/// <param name="Triangles">How many triangles an image has, with those for the shadow.</param>
/// <param name="Size">The size of the image.</param>
/// <param name="Samples">How many samples a pixel has.</param>
public sealed record StudioReport(string Device, int Images, double ImagesPerSecond, double Milliseconds, int Triangles, Size32 Size, int Samples);
