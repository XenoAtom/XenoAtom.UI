// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json.Serialization;
using XenoAtom.JsonRpc;

namespace XenoAtom.UI.Mcp;

/// <summary>What a reader outside of an application can ask it and do in it. <see cref="McpEndpoint"/> serves it.</summary>
/// <remarks>
/// A node is written as <c>12</c>, <c>12.1</c>, or <c>#save</c> for the visual with this <see cref="Visual.Id"/>. A message has at most 64 KiB, so a
/// tree and details come in pages, and a picture in parts. An error is a <see cref="JsonRpcException"/> with a code of
/// <see cref="InspectedAppErrors"/>, and its message says what to do next.
/// </remarks>
[JsonRpcContract("xenoatom.ui.app", 1, Json = typeof(InspectedAppJson))]
public interface IInspectedApp
{
    /// <summary>Tells which application it is. It answers also when the UI thread hangs.</summary>
    /// <param name="cancellationToken">Ends the call.</param>
    [Idempotent]
    Task<AppInfo> GetInfoAsync(CancellationToken cancellationToken = default);

    /// <summary>Gets a page of a tree.</summary>
    /// <param name="query">Which tree, and from where.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    [Idempotent]
    Task<NodePage> GetTreeAsync(TreeQuery query, CancellationToken cancellationToken = default);

    /// <summary>Gets what a developer asks about one node, with a page of its properties.</summary>
    /// <param name="query">Which node.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    [Idempotent]
    Task<DetailPage> GetDetailsAsync(DetailQuery query, CancellationToken cancellationToken = default);

    /// <summary>Takes a picture. The first part has <see cref="CapturePart.Info"/>, and the others the PNG.</summary>
    /// <param name="request">What to draw.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    [Idempotent, Deadline(45)]
    IAsyncEnumerable<CapturePart> CaptureAsync(CaptureRequest request, CancellationToken cancellationToken = default);

    /// <summary>Does something with a node, as a screen reader does, and tells what has changed.</summary>
    /// <param name="request">What to do.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    [Deadline(20)]
    Task<ActResult> ActAsync(ActRequest request, CancellationToken cancellationToken = default);

    /// <summary>Uses the pointer or the keyboard as a person does, and tells what has changed.</summary>
    /// <param name="request">What to do.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    [Deadline(30)]
    Task<ActResult> InputAsync(InputRequest request, CancellationToken cancellationToken = default);

    /// <summary>Sets a property, as code does, and tells what has changed.</summary>
    /// <param name="request">Which property.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    [Deadline(20)]
    Task<ActResult> SetPropertyAsync(PropertyRequest request, CancellationToken cancellationToken = default);

    /// <summary>Waits until a node is there or gone, or until the application is at rest.</summary>
    /// <param name="query">For what to wait.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    [Idempotent, Deadline(75)]
    Task<WaitResult> WaitAsync(WaitQuery query, CancellationToken cancellationToken = default);

    /// <summary>Tells what the frames of a window have cost. The application counts while a reader is connected.</summary>
    /// <param name="query">Which window, and in which time.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    [Idempotent]
    Task<FrameSummary> GetFramesAsync(FrameQuery query, CancellationToken cancellationToken = default);
}

/// <summary>The codes of the errors of <see cref="IInspectedApp"/>, beside those of <see cref="JsonRpcErrorCodes"/>.</summary>
public static class InspectedAppErrors
{
    /// <summary>The node, the property or the window is not there, or not any more.</summary>
    public const int NotFound = 1;

    /// <summary>The snapshot of a page is gone. Read again from the start.</summary>
    public const int Expired = 2;

    /// <summary>The UI thread does not answer, and the call was taken back: nothing was done.</summary>
    public const int NotAnswering = 3;

    /// <summary>The call has begun and has not ended in time. Nobody knows whether it was done, so do not repeat it without a look.</summary>
    public const int Unknown = 4;

    /// <summary>The node cannot do this, or a value is wrong.</summary>
    public const int Refused = 5;

    /// <summary>The endpoint only lets others look. See <see cref="McpEndpointOptions.IsReadOnly"/>.</summary>
    public const int ReadOnly = 6;

    /// <summary>The window has not drawn anything yet. Ask again.</summary>
    public const int NotReady = 7;

    /// <summary>Code of the application has thrown while it did this. A part can be done, so do not repeat it without a look.</summary>
    public const int Failed = 8;
}

/// <summary>An application.</summary>
/// <param name="Instance">A random id of this run.</param>
/// <param name="Name">Its name.</param>
/// <param name="ProcessId">Its process.</param>
/// <param name="IsReadOnly">Whether others can only look.</param>
public sealed record AppInfo(string Instance, string Name, int ProcessId, bool IsReadOnly);

/// <summary>Asks for a page of a tree.</summary>
/// <param name="Root">The node at which it starts, or <see langword="null"/> for all windows.</param>
/// <param name="IsVisual">Whether it has each visual, also each panel, and not only what a person perceives.</param>
/// <param name="Snapshot">The snapshot of the page before, or 0 to look now.</param>
/// <param name="Skip">The number of nodes in the pages before.</param>
/// <param name="MaxNodes">The largest number of nodes of the snapshot, or 0 for the default.</param>
public sealed record TreeQuery(string? Root = null, bool IsVisual = false, long Snapshot = 0, int Skip = 0, int MaxNodes = 0);

/// <summary>A page of a tree.</summary>
/// <param name="Snapshot">The snapshot of all pages.</param>
/// <param name="Scene">The newest scene of the windows in it.</param>
/// <param name="Nodes">The nodes of this page, each one before those in it.</param>
/// <param name="Total">The number of nodes in all pages.</param>
/// <param name="Omitted">The number of visuals that the limit of the snapshot has left out.</param>
public sealed record NodePage(long Snapshot, long Scene, IReadOnlyList<NodeInfo> Nodes, int Total, int Omitted);

/// <summary>A node.</summary>
/// <param name="Node">What names it in a call.</param>
/// <param name="Parent">The number of the node around it, or 0.</param>
/// <param name="Number">The number of its visual.</param>
/// <param name="Type">The name of its type.</param>
/// <param name="Role">What it is, a name of <see cref="Accessibility.Role"/>. It is text, so that an older reader can get a newer role.</param>
/// <param name="Bounds">Its place in the window.</param>
/// <param name="Line">The node in one line, as <see cref="Inspection.UINode.ToString"/> writes it.</param>
/// <param name="Actions">What can be done with it, names of <see cref="Accessibility.SemanticActions"/>.</param>
/// <param name="Id">Its <see cref="Visual.Id"/>.</param>
/// <param name="Name">Its name.</param>
/// <param name="Value">Its value. A secret has a dot for each character.</param>
public sealed record NodeInfo(string Node, int Parent, int Number, string Type, string Role, Box Bounds, string Line, string Actions, string? Id = null, string? Name = null, string? Value = null);

/// <summary>A place in a window, in its units.</summary>
/// <param name="X">The left side.</param>
/// <param name="Y">The top.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public readonly record struct Box(double X, double Y, double Width, double Height);

/// <summary>Asks for the details of a node.</summary>
/// <param name="Node">The node.</param>
/// <param name="Snapshot">The snapshot of the page before, or 0 to look now.</param>
/// <param name="Skip">The number of properties in the pages before.</param>
public sealed record DetailQuery(string Node, long Snapshot = 0, int Skip = 0);

/// <summary>What a developer asks about one node.</summary>
/// <param name="Snapshot">The snapshot of all pages.</param>
/// <param name="Node">The node.</param>
/// <param name="FullType">Its type with the namespace.</param>
/// <param name="WantedWidth">The width that it asks for, with its margin.</param>
/// <param name="WantedHeight">The height that it asks for, with its margin.</param>
/// <param name="VisibleBounds">The part of its place that can be seen.</param>
/// <param name="Theme">The theme.</param>
/// <param name="Styles">What somebody has set around it, the nearest one first, with the node that has set it.</param>
/// <param name="Properties">The properties of this page.</param>
/// <param name="TotalProperties">The number of properties in all pages.</param>
/// <param name="DisabledBy">The node that turns it off, or <see langword="null"/>.</param>
/// <param name="Renderer">What draws it.</param>
public sealed record DetailPage(
    long Snapshot,
    NodeInfo Node,
    string FullType,
    double WantedWidth,
    double WantedHeight,
    Box VisibleBounds,
    string Theme,
    IReadOnlyList<string> Styles,
    IReadOnlyList<PropertyInfo> Properties,
    int TotalProperties,
    string? DisabledBy = null,
    string? Renderer = null);

/// <summary>A property.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Type">Its type.</param>
/// <param name="CanSet">Whether <see cref="IInspectedApp.SetPropertyAsync"/> can set it.</param>
/// <param name="IsBound">Whether it follows a state or a function.</param>
/// <param name="Value">Its value. A long one is cut, and ends with <c>…</c>.</param>
public sealed record PropertyInfo(string Name, string Type, bool CanSet, bool IsBound, string? Value = null);

/// <summary>Asks for a picture.</summary>
/// <param name="Node">The window or the node, or <see langword="null"/> for the only window.</param>
/// <param name="Region">The part of the window, or <see langword="null"/>.</param>
/// <param name="Scale">The pixels in one unit, or 0 for those of the window.</param>
/// <param name="ShowNumbers">Whether each node has a frame with its number.</param>
/// <param name="MaxPixels">The largest number of pixels, or 0 for <see cref="DefaultMaxPixels"/>. A larger picture gets a smaller scale.</param>
public sealed record CaptureRequest(string? Node = null, Box? Region = null, double Scale = 0, bool ShowNumbers = false, int MaxPixels = 0)
{
    /// <summary>The largest number of pixels when nobody asks for more.</summary>
    public const int DefaultMaxPixels = 1_500_000;
}

/// <summary>A part of a picture.</summary>
/// <param name="Data">The next bytes of the PNG.</param>
/// <param name="Info">What the picture shows, in the first part only.</param>
public sealed record CapturePart(ReadOnlyMemory<byte> Data, CaptureInfo? Info = null);

/// <summary>What a picture shows.</summary>
/// <param name="Scene">The scene.</param>
/// <param name="Width">The pixels in a row.</param>
/// <param name="Height">The number of rows.</param>
/// <param name="X">The place in the window of its left side.</param>
/// <param name="Y">The place in the window of its top.</param>
/// <param name="Scale">The pixels in one unit.</param>
/// <param name="IsCut">Whether a part of the target cannot be seen.</param>
/// <param name="Length">The number of bytes of the PNG.</param>
public sealed record CaptureInfo(long Scene, int Width, int Height, double X, double Y, double Scale, bool IsCut, int Length);

/// <summary>Asks for an action.</summary>
/// <param name="Node">The node.</param>
/// <param name="Action">A name of <see cref="Accessibility.SemanticActions"/>.</param>
/// <param name="Value">The value for <see cref="Accessibility.SemanticActions.SetValue"/>.</param>
public sealed record ActRequest(string Node, string Action, string? Value = null);

/// <summary>Asks for another value of a property.</summary>
/// <param name="Node">The node.</param>
/// <param name="Property">The name of the property.</param>
/// <param name="Value">The value as text, as <see cref="PropertyInfo.Value"/> shows it.</param>
public sealed record PropertyRequest(string Node, string Property, string? Value = null);

/// <summary>What to do with the pointer or the keyboard.</summary>
public enum InputKind
{
    /// <summary>Moves the pointer.</summary>
    Hover,

    /// <summary>Presses a button of the pointer and lets it go.</summary>
    Click,

    /// <summary>Presses the left button, moves the pointer, and lets the button go.</summary>
    Drag,

    /// <summary>Turns the wheel.</summary>
    Wheel,

    /// <summary>Presses a key and lets it go.</summary>
    Key,
}

/// <summary>Asks for input of the pointer or the keyboard.</summary>
/// <param name="Kind">What to do.</param>
/// <param name="Node">The node over whose center the pointer goes, or the window of <paramref name="X"/> and <paramref name="Y"/>, or of a key. It can be left out when only one window is open.</param>
/// <param name="X">The place in the window, or <see langword="null"/> for the center of the node.</param>
/// <param name="Y">The place in the window, or <see langword="null"/> for the center of the node.</param>
/// <param name="ToX">Where a drag ends.</param>
/// <param name="ToY">Where a drag ends.</param>
/// <param name="DeltaX">The steps of the wheel to the right, for each turn.</param>
/// <param name="DeltaY">The steps of the wheel down, for each turn.</param>
/// <param name="Count">How many clicks, turns of the wheel or keys, from 1 to <see cref="MaxCount"/>.</param>
/// <param name="Key">A name of <see cref="Input.Key"/>.</param>
/// <param name="Modifiers">Names of <see cref="Input.KeyModifiers"/>, with a comma between them.</param>
/// <param name="Button">A name of <see cref="Input.PointerButton"/>, or <see langword="null"/> for the left one.</param>
public sealed record InputRequest(
    InputKind Kind,
    string? Node = null,
    double? X = null,
    double? Y = null,
    double? ToX = null,
    double? ToY = null,
    double DeltaX = 0,
    double DeltaY = 0,
    int Count = 1,
    string? Key = null,
    string? Modifiers = null,
    string? Button = null)
{
    /// <summary>The largest <see cref="Count"/>.</summary>
    public const int MaxCount = 100;
}

/// <summary>Which nodes to find. All that is given must match, and case does not count but for the id.</summary>
/// <param name="Role">A name of <see cref="Accessibility.Role"/>.</param>
/// <param name="Name">A part of the name.</param>
/// <param name="Id">The whole <see cref="Visual.Id"/>.</param>
/// <param name="Type">The name of the type.</param>
/// <param name="Text">A part of the name or of the value.</param>
public sealed record NodeFilter(string? Role = null, string? Name = null, string? Id = null, string? Type = null, string? Text = null)
{
    /// <summary>Gets whether it finds nothing, because nothing is given.</summary>
    [JsonIgnore]
    public bool IsEmpty => Role is null && Name is null && Id is null && Type is null && Text is null;

    /// <summary>Gets whether it needs the visual tree. Only this one has the panels.</summary>
    [JsonIgnore]
    public bool NeedsVisualTree => Id is not null || Type is not null;

    /// <summary>Gets whether a node matches.</summary>
    /// <param name="node">The node.</param>
    /// <returns>Whether all that is given matches.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="node"/> is <see langword="null"/>.</exception>
    public bool Matches(NodeInfo node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return Matches(node.Role, node.Name, node.Id, node.Type, node.Value);
    }

    internal bool Matches(string role, string? name, string? id, string type, string? value)
    {
        return !IsEmpty
            && (Role is null || role.Equals(Role, StringComparison.OrdinalIgnoreCase))
            && (Name is null || Contains(name, Name))
            && (Id is null || id == Id)
            && (Type is null || type.Equals(Type, StringComparison.OrdinalIgnoreCase))
            && (Text is null || Contains(name, Text) || Contains(value, Text));

        static bool Contains(string? value, string part) => value is not null && value.Contains(part, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Asks to wait.</summary>
/// <param name="Filter">The node, or <see langword="null"/> to wait until the application is at rest.</param>
/// <param name="IsGone">Whether to wait until no node matches.</param>
/// <param name="Seconds">How long at most, up to <see cref="MaxSeconds"/>.</param>
public sealed record WaitQuery(NodeFilter? Filter = null, bool IsGone = false, double Seconds = 10)
{
    /// <summary>The largest <see cref="Seconds"/>.</summary>
    public const double MaxSeconds = 60;
}

/// <summary>What came of waiting.</summary>
/// <param name="IsMet">Whether it has happened. Otherwise the time was over.</param>
/// <param name="Scene">The newest scene.</param>
/// <param name="Node">The first node that matches.</param>
public sealed record WaitResult(bool IsMet, long Scene, NodeInfo? Node = null);

/// <summary>Asks what frames have cost.</summary>
/// <param name="Window">The window, or <see langword="null"/> for the only one.</param>
/// <param name="Seconds">How far to look back.</param>
public sealed record FrameQuery(string? Window = null, double Seconds = 10);

/// <summary>What the frames of a window have cost. Times are in milliseconds.</summary>
/// <param name="Frames">The frames that were shown.</param>
/// <param name="HiddenFrames">The frames that were drawn and could not be shown.</param>
/// <param name="FrameTime">The time of a frame on the window thread.</param>
/// <param name="Scenes">The scenes that the UI thread has made.</param>
/// <param name="ReplacedScenes">The scenes that were never drawn, because a newer one came first.</param>
/// <param name="UpdateTime">The time of an update on the UI thread.</param>
/// <param name="AllocatedByUpdates">The bytes that all updates have allocated.</param>
/// <param name="AllocatedByFrames">The bytes that all frames have allocated.</param>
/// <param name="LastUpdate">The newest update.</param>
public sealed record FrameSummary(int Frames, int HiddenFrames, Times FrameTime, int Scenes, int ReplacedScenes, Times UpdateTime, long AllocatedByUpdates, long AllocatedByFrames, UpdateInfo? LastUpdate = null);

/// <summary>How a time is distributed, in milliseconds.</summary>
/// <param name="P50">Half of them took no longer.</param>
/// <param name="P99">99 of 100 took no longer.</param>
/// <param name="Worst">The longest one.</param>
public readonly record struct Times(double P50, double P99, double Worst);

/// <summary>An update on the UI thread.</summary>
/// <param name="Scene">The scene that it has made.</param>
/// <param name="Milliseconds">Its time.</param>
/// <param name="Rounds">How often it measured and arranged. More than one means that the layout has changed itself.</param>
/// <param name="Measured">The visuals that were measured.</param>
/// <param name="Arranged">The visuals that were arranged.</param>
/// <param name="RecordedGroups">The groups that were drawn again.</param>
/// <param name="ReusedGroups">The groups that were taken from the scene before.</param>
public sealed record UpdateInfo(long Scene, double Milliseconds, int Rounds, int Measured, int Arranged, int RecordedGroups, int ReusedGroups);

/// <summary>What came of an action.</summary>
/// <param name="IsDone">Whether it was done. A node that is disabled or hidden refuses.</param>
/// <param name="IsQuiet">Whether the application came to rest. Otherwise it still changes something.</param>
/// <param name="Scene">The newest scene.</param>
/// <param name="Changes">What has changed in the semantic tree: <c>+</c> is new, <c>-</c> is gone, <c>~</c> is different.</param>
/// <param name="OmittedChanges">The number of changes that are left out.</param>
public sealed record ActResult(bool IsDone, bool IsQuiet, long Scene, IReadOnlyList<string> Changes, int OmittedChanges);

/// <summary>The JSON of <see cref="IInspectedApp"/>, without reflection.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppInfo))]
[JsonSerializable(typeof(TreeQuery))]
[JsonSerializable(typeof(NodePage))]
[JsonSerializable(typeof(DetailQuery))]
[JsonSerializable(typeof(DetailPage))]
[JsonSerializable(typeof(CaptureRequest))]
[JsonSerializable(typeof(CapturePart))]
[JsonSerializable(typeof(ActRequest))]
[JsonSerializable(typeof(PropertyRequest))]
[JsonSerializable(typeof(InputRequest))]
[JsonSerializable(typeof(WaitQuery))]
[JsonSerializable(typeof(WaitResult))]
[JsonSerializable(typeof(FrameQuery))]
[JsonSerializable(typeof(FrameSummary))]
[JsonSerializable(typeof(ActResult))]
public sealed partial class InspectedAppJson : JsonSerializerContext;
