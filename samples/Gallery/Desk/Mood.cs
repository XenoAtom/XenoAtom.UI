// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;

namespace Gallery.Desk;

/// <summary>The colors of a landscape: the sky from the top to the ground, the sun, and the hills from the far one to the near one.</summary>
internal sealed record Mood(string Name, Color High, Color Low, Color Sun, Color Far, Color Middle, Color Near)
{
    public static Mood[] All { get; } =
    [
        Create("Dusk", "#2B1B5A", "#FF8A5C", "#FFD98A", "#7A3E8E", "#4A2A73", "#24174A"),
        Create("Noon", "#3C9DF2", "#BFE7FF", "#FFF3B0", "#8CCB7E", "#4E9E63", "#2A6B4C"),
        Create("Autumn", "#F2A65A", "#FDE7B5", "#FFF6D8", "#D9713C", "#A3452C", "#5C2A24"),
        Create("Mist", "#8FA6B5", "#E7ECEB", "#FFFFFF", "#A9BBC2", "#7C939E", "#4F6572"),
        Create("Rose", "#E85D8A", "#FFD3C2", "#FFF0E0", "#C04A86", "#7F326F", "#461F4E"),
        Create("Night", "#060B26", "#27407A", "#EAF1FF", "#1D2F63", "#131F47", "#0A122C"),
    ];

    private static Mood Create(string name, string high, string low, string sun, string far, string middle, string near)
        => new(name, Color.Parse(high), Color.Parse(low), Color.Parse(sun), Color.Parse(far), Color.Parse(middle), Color.Parse(near));
}
