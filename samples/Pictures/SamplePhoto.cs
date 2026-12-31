// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Pictures;

/// <summary>The shape is known before the file loads, so the wall can place its rows at once.</summary>
internal sealed record SamplePhoto(string Path, string Name, string Description, double Shape)
{
    public static SamplePhoto[] All { get; } =
    [
        new("Pictures/first-light.jpg", "First light", "Sunrise on a snowy peak.", 1600d / 1067),
        new("Pictures/lake-in-the-morning.jpg", "Lake in the morning", "A pine-covered island casts a rippled reflection in the morning mist.", 1600d / 1067),
        new("Pictures/red-dunes.jpg", "Red dunes", "A sunlit ridge winds between the deep shadows of red sand dunes.", 1067d / 1600),
        new("Pictures/harbor.jpg", "Harbor at dusk", "Cranes stand against the evening sky above the lights of a port.", 1600d / 1067),
        new("Pictures/forest-fog.jpg", "Fog in the forest", "Tall conifers fade into mist beyond a carpet of ferns.", 1067d / 1600),
        new("Pictures/northern-light.jpg", "Northern light", "Green curtains of light hang over a snowy fjord.", 16d / 9),
        new("Pictures/machine-hall.jpg", "Machine hall", "Daylight falls across a row of green generators in a power station.", 1600d / 1067),
        new("Pictures/poppy.jpg", "Poppy", "Sunlight shines through the crinkled red petals of a poppy.", 1),
        new("Pictures/white-sails.jpg", "Sails at noon", "Two sailboats cross a sparkling blue sea below a rocky cliff.", 1600d / 1067),
        new("Pictures/steel-bridge.jpg", "Steel bridge", "Riveted steel beams cross the sky beneath a railway bridge.", 1600d / 1067),
        new("Pictures/winter-pass.jpg", "Winter pass", "A winding road cuts through the snow between rocky slopes.", 1067d / 1600),
        new("Pictures/breaking-wave.jpg", "Breaking wave", "White spray flies from the crest of a curling turquoise wave.", 1600d / 1067),
        new("Pictures/blue-hour.jpg", "Blue hour", "Warm lights pick out the pipes and towers of a refinery at twilight.", 1067d / 1600),
        new("Pictures/green-valley.jpg", "Green valley", "Long shadows stretch across green fields divided by hedgerows.", 1600d / 1067),
        new("Pictures/foundry.jpg", "Foundry", "Golden sparks scatter from a stream of molten iron.", 1),
        new("Pictures/turbine.jpg", "Turbine", "Curved silver fan blades radiate from a dark hub.", 1600d / 1067),
        new("Pictures/spillway.jpg", "Spillway", "Water pours through a concrete dam into a cloud of spray.", 1600d / 1067),
        new("Pictures/autumn-stream.jpg", "Autumn stream", "A woodland stream cascades over mossy rocks and fallen leaves.", 1600d / 1067),
        new("Pictures/wind-farm.jpg", "Wind farm", "White wind turbines rise from the sea in the evening haze.", 1600d / 1067),
    ];

    public static SamplePhoto NorthernLight { get; } = All.Single(static photo => photo.Name == "Northern light");
}
