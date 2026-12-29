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
    [Idempotent]
    IAsyncEnumerable<CapturePart> CaptureAsync(CaptureRequest request, CancellationToken cancellationToken = default);

    /// <summary>Does something with a node, as a screen reader does, and tells what has changed.</summary>
    /// <param name="request">What to do.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    [Deadline(20)]
    Task<ActResult> ActAsync(ActRequest request, CancellationToken cancellationToken = default);

    /// <summary>Sets a property, as code does, and tells what has changed.</summary>
    /// <param name="request">Which property.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    [Deadline(20)]
    Task<ActResult> SetPropertyAsync(PropertyRequest request, CancellationToken cancellationToken = default);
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
[JsonSerializable(typeof(ActResult))]
public sealed partial class InspectedAppJson : JsonSerializerContext;
