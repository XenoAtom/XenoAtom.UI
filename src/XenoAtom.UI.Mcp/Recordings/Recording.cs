// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Serialization;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Model;

/// <summary>What an app did for a while, to look at on another computer. See the page about the inspector for what is in it and what never is.</summary>
/// <param name="Format">Always <see cref="FormatName"/>.</param>
/// <param name="Version">The version of the file. What only adds a member does not need another one.</param>
/// <param name="App">The name of the app.</param>
/// <param name="Windows">Its windows at the end.</param>
/// <param name="Frames">The frames of each window.</param>
/// <param name="Changes">The changes, the oldest one first.</param>
/// <param name="Messages">The exceptions and warnings, as lines.</param>
/// <param name="Nodes">The visual tree at the end, each node before those in it.</param>
internal sealed record Recording(
    string Format,
    int Version,
    string App,
    IReadOnlyList<WindowInfo> Windows,
    IReadOnlyList<RecordedFrames> Frames,
    IReadOnlyList<ChangeInfo> Changes,
    IReadOnlyList<string> Messages,
    IReadOnlyList<RecordedNode> Nodes)
{
    public const string FormatName = "xenoatom.ui.recording";
    public const int NewestVersion = 1;
}

/// <summary>The frames of a window. The members are those of a <see cref="FramePage"/>.</summary>
internal sealed record RecordedFrames(string Window, IReadOnlyList<SceneInfo> Scenes, IReadOnlyList<FrameInfo> Frames, IReadOnlyList<FrameTime> GpuTimes, IReadOnlyList<FrameTime> ShownTimes);

/// <summary>A visual, without its name and its value.</summary>
/// <param name="Number">Its number.</param>
/// <param name="Parent">The number of the one around it, or 0 for a window.</param>
/// <param name="Type">The name of its type.</param>
/// <param name="Role">What it is for a person.</param>
/// <param name="Bounds">Its place in the window.</param>
/// <param name="Id">Its <see cref="Visual.Id"/>.</param>
internal sealed record RecordedNode(int Number, int Parent, string Type, string Role, Box Bounds, string? Id = null);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
    MaxDepth = RecordingFile.MaxDepth,
    RespectNullableAnnotations = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip)]
[JsonSerializable(typeof(Recording))]
internal sealed partial class RecordingJson : JsonSerializerContext;
