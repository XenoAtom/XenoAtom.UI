// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace Compare;

/// <summary>What all apps of the comparison show: the same rows, the same texts and the same sizes.</summary>
public static class Sample
{
    public const int RowCount = 100_000;

    /// <summary>The color of the small square in the lower right corner. The program that measures finds the end of the window with it.</summary>
    public const uint CornerColor = 0xFF1060F0;

    public static List<Row> CreateRows()
    {
        var rows = new List<Row>(RowCount);
        for (var i = 0; i < RowCount; i++)
        {
            rows.Add(new Row(i));
        }

        return rows;
    }

    /// <summary>Creates the text of the editor. Each line is shorter than the editor is wide, so no line is broken.</summary>
    public static string CreateText(string[] args)
    {
        var index = Array.IndexOf(args, "--lines");
        var count = index < 0 ? 20 : int.Parse(args[index + 1], CultureInfo.InvariantCulture);
        return string.Join('\n', Enumerable.Range(1, count).Select(static i => $"Line {i}: the service has answered in {i * 37 % 900} ms"));
    }

    public static bool UsesGpu(string[] args) => args.Contains("--gpu");
}

/// <summary>A row of the list.</summary>
public sealed class Row(int index)
{
    public int Index { get; } = index;

    public string Name { get; } = string.Create(CultureInfo.InvariantCulture, $"Service {index}");

    public string Machine { get; } = string.Create(CultureInfo.InvariantCulture, $"machine-{index % 97}");

    public string Memory { get; } = string.Create(CultureInfo.InvariantCulture, $"{index * 37L % 900 + 20} MiB");

    /// <summary>Gets the color of the square of this row. It contains the number of the row, so a picture tells which rows it shows.</summary>
    public uint Color => 0xFF800000u + ((uint)Index * 64);
}
