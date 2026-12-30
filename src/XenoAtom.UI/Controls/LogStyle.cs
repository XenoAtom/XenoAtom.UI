// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.Drawing.Text;

namespace XenoAtom.UI.Controls;

/// <summary>How a program wants a part of a line to look. A color is 0 for the usual one, or has its kind in the upper byte.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 2)]
internal readonly record struct LogStyle(uint Ink, uint Ground, LogMarks Marks)
{
    private const uint IsIndex = 1u << 24;
    private const uint IsRgb = 2u << 24;

    /// <summary>Creates one of the 256 colors of a terminal.</summary>
    public static uint FromIndex(int index) => IsIndex | (byte)index;

    public static uint FromRgb(int red, int green, int blue) => IsRgb | ((uint)(byte)red << 16) | ((uint)(byte)green << 8) | (byte)blue;

    /// <summary>Gets the number of the color, or -1 when it is none of the 256.</summary>
    public static int GetIndex(uint color) => (color & IsIndex) != 0 ? (byte)color : -1;

    /// <summary>Gets the color as it is, also one of the 256 as xterm shows it.</summary>
    public static Color GetColor(uint color)
    {
        if (GetIndex(color) is not (>= 0 and var index))
        {
            return Color.FromSrgb((byte)(color >> 16), (byte)(color >> 8), (byte)color);
        }

        if (index < 16)
        {
            // Two of the dark ones and all light ones are as in the settings of xterm.
            var level = index == 7 ? 229 : index == 8 ? 127 : index < 8 ? 205 : 255;
            return index is 7 or 8 ? Color.FromSrgb((byte)level, (byte)level, (byte)level) : Color.FromSrgb(GetPart(1), GetPart(2), GetPart(4));

            byte GetPart(int bit) => (byte)((index & bit) != 0 ? level : 0);
        }

        if (index >= 232)
        {
            var gray = (byte)(8 + ((index - 232) * 10));
            return Color.FromSrgb(gray, gray, gray);
        }

        index -= 16;
        return Color.FromSrgb(GetStep(index / 36), GetStep(index / 6 % 6), GetStep(index % 6));

        static byte GetStep(int step) => (byte)(step == 0 ? 0 : 55 + (step * 40));
    }
}

[Flags]
internal enum LogMarks : byte
{
    None = 0,
    Bold = 1,
    Faint = 2,
    Underline = 4,
    Strikethrough = 8,

    /// <summary>The colors of the letters and of the ground are exchanged.</summary>
    Inverse = 16,
}

/// <summary>From where on a style counts, until the next one.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 2)]
internal readonly record struct LogRun(ushort Start, LogStyle Style);
