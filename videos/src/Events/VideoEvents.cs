// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Videos.Events;

/// <summary>All events, the newest one last. A command without an event means this one.</summary>
internal static class VideoEvents
{
    public static VideoEvent[] All { get; } = [Launch_1_0.LaunchEvent.Value];

    /// <summary>Finds an event by its name, or the newest one without a name.</summary>
    public static VideoEvent Find(string? name)
        => name is null ? All[^1] : Array.Find(All, one => one.Name == name) ?? throw new VideosException($"There is no event \"{name}\". There are: {string.Join(", ", All.Select(static one => one.Name))}.");
}
