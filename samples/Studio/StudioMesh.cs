// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Numerics;
using System.Runtime.InteropServices;

namespace Studio;

/// <summary>A corner of a triangle, as the GPU reads it.</summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct StudioVertex(Vector3 Position, Vector3 Normal);

/// <summary>The part of the buffers that has one shape.</summary>
internal readonly record struct StudioPart(int FirstIndex, int IndexCount, int FirstVertex);

/// <summary>All shapes in two buffers. Each one has the height 1 and its middle at the origin, and only smooth edges, which the line around the selected object needs.</summary>
internal sealed class StudioMesh
{
    private readonly List<StudioVertex> _vertices = [];
    private readonly List<uint> _indices = [];
    private readonly StudioPart[] _parts = new StudioPart[Enum.GetValues<StudioShape>().Length];

    // The indices of a part count from its first vertex.
    private int _firstVertex;

    public StudioMesh()
    {
        Add(StudioShape.Sphere, () => AddTurned(GetArc(default, .5f, -90, 90, 40), 72));
        Add(StudioShape.Cube, () => AddCube(.44f, .09f));
        Add(StudioShape.Ring, () => AddTube(static t => new Vector3(MathF.Cos(t), 0, MathF.Sin(t)) * .355f, .145f, 96, 32));
        Add(StudioShape.Knot, () => AddTube(GetKnot, .105f, 320, 24));
        Add(StudioShape.Cone, () => AddTurned(GetCone(.46f, .06f, .05f), 72));
        Floor = Add(() =>
        {
            ReadOnlySpan<Vector3> corners = [new(-40, 0, -40), new(-40, 0, 40), new(40, 0, 40), new(40, 0, -40)];
            foreach (var corner in corners)
            {
                _vertices.Add(new StudioVertex(corner, Vector3.UnitY));
            }

            AddQuad(0, 1, 2, 3);
        });
    }

    public ReadOnlySpan<StudioVertex> Vertices => CollectionsMarshal.AsSpan(_vertices);

    public ReadOnlySpan<uint> Indices => CollectionsMarshal.AsSpan(_indices);

    public StudioPart Floor { get; }

    public StudioPart this[StudioShape shape] => _parts[(int)shape];

    private static Vector3 GetKnot(float t)
    {
        var radius = 1 + (.42f * MathF.Cos(3 * t));
        return new Vector3(radius * MathF.Cos(2 * t), .5f * MathF.Sin(3 * t), radius * MathF.Sin(2 * t)) * .278f;
    }

    /// <summary>Gets the points of a part of a circle, and where they look. The angles are in degrees, and 0 is at the right.</summary>
    private static List<(Vector2 Point, Vector2 Normal)> GetArc(Vector2 center, float radius, float start, float end, int steps)
    {
        var points = new List<(Vector2, Vector2)>();
        for (var i = 0; i <= steps; i++)
        {
            var (sin, cos) = MathF.SinCos(float.DegreesToRadians(start + ((end - start) * i / steps)));
            points.Add((center + (new Vector2(cos, sin) * radius), new Vector2(cos, sin)));
        }

        return points;
    }

    private static List<(Vector2 Point, Vector2 Normal)> GetCone(float radius, float edge, float tip)
    {
        // The side touches the round edge below and the round tip.
        var (below, above) = (new Vector2(radius - edge, -.5f + edge), new Vector2(0, .5f - tip));
        var way = above - below;
        var side = float.RadiansToDegrees(MathF.Atan2(way.Y, way.X) - MathF.Acos((edge - tip) / way.Length()));
        return [(new Vector2(0, -.5f), -Vector2.UnitY), .. GetArc(below, edge, -90, side, 8), .. GetArc(above, tip, side, 90, 10)];
    }

    private void Add(StudioShape shape, Action create) => _parts[(int)shape] = Add(create);

    private StudioPart Add(Action create)
    {
        var (vertex, index) = (_firstVertex, _) = (_vertices.Count, _indices.Count);
        create();

        // The front of a triangle is where its corners look.
        for (var i = index; i < _indices.Count; i += 3)
        {
            var (a, b, c) = (_vertices[vertex + (int)_indices[i]], _vertices[vertex + (int)_indices[i + 1]], _vertices[vertex + (int)_indices[i + 2]]);
            if (Vector3.Dot(Vector3.Cross(b.Position - a.Position, c.Position - a.Position), a.Normal + b.Normal + c.Normal) < 0)
            {
                (_indices[i + 1], _indices[i + 2]) = (_indices[i + 2], _indices[i + 1]);
            }
        }

        return new StudioPart(index, _indices.Count - index, vertex);
    }

    private void AddQuad(int a, int b, int c, int d) => _indices.AddRange([(uint)a, (uint)b, (uint)c, (uint)a, (uint)c, (uint)d]);

    /// <summary>Turns a line around the axis that goes up.</summary>
    private void AddTurned(List<(Vector2 Point, Vector2 Normal)> line, int steps) => AddGrid(steps, line.Count - 1, (i, j) =>
    {
        var (sin, cos) = MathF.SinCos(MathF.Tau * i / steps);
        var (point, normal) = line[j];
        return new StudioVertex(new Vector3(point.X * cos, point.Y, point.X * sin), new Vector3(normal.X * cos, normal.Y, normal.X * sin));
    });

    /// <summary>Makes a closed tube around a line.</summary>
    private void AddTube(Func<float, Vector3> line, float radius, int steps, int sides) => AddGrid(steps, sides, (i, j) =>
    {
        var t = MathF.Tau * i / steps;
        var way = Vector3.Normalize(line(t + .001f) - line(t - .001f));
        var aside = Vector3.Normalize(Vector3.Cross(way, line(t)));
        var (sin, cos) = MathF.SinCos(MathF.Tau * j / sides);
        var normal = (Vector3.Cross(aside, way) * cos) + (aside * sin);
        return new StudioVertex(line(t) + (normal * radius), normal);
    });

    private void AddCube(float half, float edge)
    {
        // The height is 1, as of all shapes.
        var scale = .5f / half;
        const int Steps = 7;
        for (var face = 0; face < 6; face++)
        {
            var (axis, sign) = (face / 2, face % 2 == 0 ? 1 : -1);
            AddGrid((2 * Steps) + 1, (2 * Steps) + 1, (i, j) =>
            {
                Vector3 point = default;
                (point[axis], point[(axis + 1) % 3], point[(axis + 2) % 3]) = (sign * half, GetStep(i), GetStep(j));
                var inner = Vector3.Clamp(point, new Vector3(edge - half), new Vector3(half - edge));
                var normal = Vector3.Normalize(point - inner);
                return new StudioVertex((inner + (normal * edge)) * scale, normal);
            });
        }

        // The round edges have all steps, and the flat part between them one.
        float GetStep(int i)
        {
            var (side, step) = i <= Steps ? (-1, Steps - i) : (1, i - Steps - 1);
            return side * (half - edge + (edge * MathF.Tan(MathF.PI / 4 * step / Steps)));
        }
    }

    private void AddGrid(int width, int height, Func<int, int, StudioVertex> get)
    {
        var first = _vertices.Count - _firstVertex;
        for (var i = 0; i <= width; i++)
        {
            for (var j = 0; j <= height; j++)
            {
                _vertices.Add(get(i, j));
            }
        }

        for (var i = 0; i < width; i++)
        {
            for (var j = 0; j < height; j++)
            {
                var corner = first + (i * (height + 1)) + j;
                AddQuad(corner, corner + height + 1, corner + height + 2, corner + 1);
            }
        }
    }
}
