// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json.Serialization;
using XenoAtom.JsonRpc;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Mcp;

/// <summary>What a reader outside of an application can ask it and do in it. <see cref="McpEndpoint"/> serves it.</summary>
/// <remarks>
/// A node is written as <c>12</c>, <c>12.1</c>, or <c>#save</c> for the visual with this <see cref="Visual.Id"/>. A message has at most 64 KiB, so a
/// tree and details come in pages, and a picture in parts. An error is a <see cref="JsonRpcException"/> with a code of
/// <see cref="InspectedAppErrors"/>, and its message says what to do next.
/// <para>
/// The contract only grows, and the build compares it with the file in <c>contracts</c>. An application refuses a member that it does not know. So a member that a
/// request gets later can be <see langword="null"/> and has <c>[property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]</c>: a newer reader
/// sends it only when it needs it.
/// </para>
/// </remarks>
[JsonRpcContract("xenoatom.ui.app", 1, Minor = 6, Json = typeof(InspectedAppJson))]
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

    /// <summary>Finds what a person sees at some places of a window.</summary>
    /// <param name="request">The places.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    [Idempotent]
    Task<PickResult> PickAsync(PickRequest request, CancellationToken cancellationToken = default);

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

    /// <summary>Sets or overrides a property, or ends an override, and tells what has changed.</summary>
    /// <param name="request">Which property.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    [Deadline(20)]
    Task<ActResult> SetPropertyAsync(PropertyRequest request, CancellationToken cancellationToken = default);

    /// <summary>Waits until a node is there or gone, or until the application is at rest.</summary>
    /// <param name="query">For what to wait.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    [Idempotent, Deadline(75)]
    Task<WaitResult> WaitAsync(WaitQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tells what the frames of a window have cost and what has led to them, or why one node was measured and drawn. The application writes this down while a
    /// reader is connected.
    /// </summary>
    /// <param name="query">About what.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    [Idempotent]
    Task<Explanation> ExplainAsync(ExplainQuery query, CancellationToken cancellationToken = default);

    /// <summary>Changes how the application looks for a while, waits until it is at rest, and tells how it looks now.</summary>
    /// <param name="request">What to change. Without any change it only tells the look, also when the application only lets you look.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    /// <returns>The theme and its settings, the size and the scale of each window, and what has a theme of its own.</returns>
    /// <exception cref="JsonRpcException">There is no such node, theme, color, density or direction, a number is not possible, or the application is read only.</exception>
    [Deadline(20)]
    Task<Explanation> LookAsync(LookRequest request, CancellationToken cancellationToken = default);

    /// <summary>Gets the last exceptions of the application and the warnings of the framework, the newest one last. They are kept from the start of the endpoint.</summary>
    /// <param name="cancellationToken">Ends the call.</param>
    /// <returns>Each message with its time. One that quotes a secret is without its text.</returns>
    [Idempotent]
    Task<Explanation> GetMessagesAsync(CancellationToken cancellationToken = default);

    /// <summary>Tells what only the running visual knows, and how a test finds it again.</summary>
    /// <param name="request">Which visual.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    /// <returns>The answer. Without a visual, such as when nobody has the keyboard, it has no node.</returns>
    /// <exception cref="JsonRpcException">There is no such node or window.</exception>
    [Idempotent]
    Task<ProbeResult> ProbeAsync(ProbeRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tells the state of the application at once, and then each time that something of it is different, at most four times in a second. While the application
    /// rests, nothing runs and nothing comes. It also tells when the UI thread hangs.
    /// </summary>
    /// <param name="request">What to tell beside the windows.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    [Idempotent]
    IAsyncEnumerable<AppState> WatchAsync(WatchRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets what a window has done since the last call: its scenes and its frames as numbers, and the times that the GPU and the display have told, which come later
    /// or never. It answers also when the UI thread hangs.
    /// </summary>
    /// <param name="query">Which window, and where the last call has ended.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    /// <exception cref="JsonRpcException">There is no such window.</exception>
    [Idempotent]
    Task<FramePage> GetFramesAsync(FrameQuery query, CancellationToken cancellationToken = default);

    /// <summary>Gets what has changed and what has run because of it, with a field for each part. <see cref="ExplainAsync"/> has it as text.</summary>
    /// <param name="query">Which changes.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    /// <exception cref="JsonRpcException">There is no such window.</exception>
    [Idempotent]
    Task<ChangePage> GetChangesAsync(ChangeQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Says who the reader is. From then on it has a name and a color that no other reader has, and the user sees its pointer in the windows of the application. A later call
    /// gives it another name.
    /// </summary>
    /// <param name="request">Who it is.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    /// <returns>What it is called here.</returns>
    [Idempotent]
    Task<AgentInfo> IntroduceAsync(AgentRequest request, CancellationToken cancellationToken = default);

    /// <summary>Gets who is connected, and what each has done last. <see cref="AppState.Agents"/> says when there is something new.</summary>
    /// <param name="cancellationToken">Ends the call.</param>
    /// <returns>The readers, in the order in which they came.</returns>
    [Idempotent]
    Task<AgentList> GetAgentsAsync(CancellationToken cancellationToken = default);

    /// <summary>Gets what is in some cells of a grid, also of those that nobody sees. Nothing is scrolled for it, and nothing is loaded.</summary>
    /// <param name="query">Which cells.</param>
    /// <param name="cancellationToken">Ends the call.</param>
    /// <returns>The rows from the first one on that fit into a message. It is at least one.</returns>
    /// <exception cref="JsonRpcException">There is no such node, or it is no grid with texts.</exception>
    [Idempotent]
    Task<CellPage> GetCellsAsync(CellQuery query, CancellationToken cancellationToken = default);
}

/// <summary>The cells that <see cref="IInspectedApp.GetCellsAsync"/> reads. All numbers begin at 0.</summary>
/// <param name="Node">The grid.</param>
/// <param name="Row">The first row, or in a data grid the index of the first item.</param>
/// <param name="Column">The first column. In a data grid only the visible ones count.</param>
/// <param name="RowCount">The number of rows.</param>
/// <param name="ColumnCount">The number of columns.</param>
public sealed record CellQuery(string Node, int Row = 0, int Column = 0, int RowCount = 50, int ColumnCount = 20);

/// <summary>What is in some cells of a grid, the answer of <see cref="IInspectedApp.GetCellsAsync"/>.</summary>
/// <param name="Node">The grid.</param>
/// <param name="TotalRows">The number of rows of the whole grid.</param>
/// <param name="TotalColumns">The number of its columns.</param>
/// <param name="Row">The first row of this page.</param>
/// <param name="Column">The first column of this page.</param>
/// <param name="ColumnTitles">The title of each column of this page.</param>
/// <param name="Rows">The rows.</param>
public sealed record CellPage(NodeInfo Node, int TotalRows, int TotalColumns, int Row, int Column, IReadOnlyList<string> ColumnTitles, IReadOnlyList<CellRowInfo> Rows);

/// <summary>A row of a <see cref="CellPage"/>.</summary>
/// <param name="Title">Its title, or an empty text.</param>
/// <param name="Texts">A text for each column of the page, or <see langword="null"/> for a cell that the app has not loaded. A very long one is cut.</param>
public sealed record CellRowInfo(string Title, IReadOnlyList<string?> Texts);

/// <summary>The name with which a reader introduces itself, for <see cref="IInspectedApp.IntroduceAsync"/>.</summary>
/// <param name="Name">Its name, such as <c>Claude: tests of the dialog</c>. It is cut to one line with at most 40 characters.</param>
/// <param name="IsPerson">Whether a person uses it, such as an inspector. Then it has no pointer, and what it does is not slower for somebody who watches.</param>
public sealed record AgentRequest(string Name, bool IsPerson = false);

/// <summary>Who a reader is, as people see it: a number, a name and a color, which its pointer has too.</summary>
/// <param name="Number">The number of its connection.</param>
/// <param name="Name">Its name. The part before a colon stands beside its pointer. When another one has this part already, there is a number behind it.</param>
/// <param name="Color">Its color, as <c>#RRGGBB</c>. It is empty for the tool of a person.</param>
/// <param name="ColorName">The word for the color.</param>
/// <param name="IsPerson">Whether a person uses it.</param>
/// <param name="HasPointer">Whether the user sees a pointer of it.</param>
public sealed record AgentInfo(int Number, string Name, string Color, string ColorName, bool IsPerson = false, bool HasPointer = false);

/// <summary>One thing that a reader has done, such as a click, and when. The times are microseconds on the clock of <see cref="FramePage"/>.</summary>
/// <param name="What">What it was, such as <c>press</c>. It never has a text that was written.</param>
/// <param name="Window">The window.</param>
/// <param name="Node">The node, or <see langword="null"/>.</param>
/// <param name="Start">When it began. No other step of the same reader has this time.</param>
/// <param name="End">When it ended, or <see langword="null"/> while it goes on.</param>
public sealed record AgentStep(string What, string Window, string? Node, long Start, long? End);

/// <summary>A reader and its last steps, one entry of an <see cref="AgentList"/>.</summary>
/// <param name="Agent">Who it is.</param>
/// <param name="Steps">What it has done, the oldest first, with at most <see cref="MaxSteps"/>.</param>
public sealed record AgentEntry(AgentInfo Agent, IReadOnlyList<AgentStep> Steps)
{
    /// <summary>The largest number of <see cref="Steps"/>.</summary>
    public const int MaxSteps = 30;
}

/// <summary>All readers that are connected and what they have done, the answer of <see cref="IInspectedApp.GetAgentsAsync"/>.</summary>
/// <param name="Agents">The readers.</param>
/// <param name="Own">The number of the one who asks.</param>
public sealed record AgentList(IReadOnlyList<AgentEntry> Agents, int Own);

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

    /// <summary>Nothing of a node can be seen, so there is no picture of it.</summary>
    public const int NotVisible = 9;
}

/// <summary>Which application answers and what it can do, the answer of <see cref="IInspectedApp.GetInfoAsync"/>.</summary>
/// <param name="Instance">A random id of this run.</param>
/// <param name="Name">Its name.</param>
/// <param name="ProcessId">Its process.</param>
/// <param name="IsReadOnly">Whether others can only look.</param>
/// <param name="Version">What it can do: the minor version of the contract that it serves.</param>
public sealed record AppInfo(string Instance, string Name, int ProcessId, bool IsReadOnly, int Version = 0);

/// <summary>What <see cref="IInspectedApp.GetTreeAsync"/> returns: which nodes, how much of each, and which page.</summary>
/// <param name="Root">The node at which it starts, or <see langword="null"/> for all windows.</param>
/// <param name="IsVisual">Whether it has each visual, also each panel, and not only what a person perceives.</param>
/// <param name="Snapshot">The snapshot of the page before, or 0 to look now.</param>
/// <param name="Skip">The number of nodes in the pages before.</param>
/// <param name="MaxNodes">The largest number of nodes of the snapshot, or 0 for the default. With a filter it is the largest number that is searched.</param>
/// <param name="Filter">Which nodes to get, or <see langword="null"/> for all. It searches the whole texts, and not only what the answer has of them.</param>
/// <param name="HasSemantics">
/// Whether each node has its <see cref="NodeInfo.Semantics"/> instead of its line, and the first page the windows. This is for programs: the texts are only
/// cut when a message could not hold them.
/// </param>
/// <param name="Open">
/// The numbers of the nodes that tell what is in them, at most <see cref="MaxOpen"/>, or <see langword="null"/> for all. Another one with something in it has
/// <see cref="NodeInfo.IsCut"/>. This is for a program that shows a tree in which a person opens nodes: a look then costs only what is shown.
/// </param>
/// <param name="Reveal">A node to which the tree is opened too, or <see langword="null"/>. It counts only with <paramref name="Open"/>.</param>
public sealed record TreeQuery(
    string? Root = null,
    bool IsVisual = false,
    long Snapshot = 0,
    int Skip = 0,
    int MaxNodes = 0,
    NodeFilter? Filter = null,
    bool HasSemantics = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<int>? Open = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reveal = null)
{
    /// <summary>The largest number of nodes in <see cref="Open"/>.</summary>
    public const int MaxOpen = 4000;
}

/// <summary>A part of the tree of a window, the answer of <see cref="IInspectedApp.GetTreeAsync"/>.</summary>
/// <param name="Snapshot">The snapshot of all pages, or 0 when this is the only one.</param>
/// <param name="Scene">The newest scene, such as <c>12</c>, or with several windows the one of each, such as <c>12 of [1], 3 of [40]</c>.</param>
/// <param name="Nodes">The nodes of this page, each one before those in it.</param>
/// <param name="Total">The number of nodes in all pages.</param>
/// <param name="Omitted">The number of visuals that the limit of the snapshot has left out, so they are not searched either.</param>
/// <param name="Windows">The windows, in the first page of a query with <see cref="TreeQuery.HasSemantics"/>.</param>
/// <param name="Revealed">
/// For <see cref="TreeQuery.Reveal"/> the node in this tree: this one, or the nearest one around it that the tree has. Only the first page has it.
/// </param>
public sealed record NodePage(
    long Snapshot, string Scene, IReadOnlyList<NodeInfo> Nodes, int Total, int Omitted, IReadOnlyList<WindowInfo>? Windows = null, string? Revealed = null);

/// <summary>An open window with its size, its newest scene and its focus. <see cref="NodePage"/> and <see cref="AppState"/> have them.</summary>
/// <param name="Window">Its node.</param>
/// <param name="Scene">The number of its newest scene.</param>
/// <param name="Width">Its width, in its units.</param>
/// <param name="Height">Its height.</param>
/// <param name="Scale">The pixels in one unit.</param>
/// <param name="IsActive">Whether it gets the keys.</param>
/// <param name="Focus">The node with the keyboard, or <see langword="null"/>.</param>
public sealed record WindowInfo(string Window, long Scene, double Width, double Height, double Scale, bool IsActive, string? Focus = null);

/// <summary>A visual in the tree that a reader gets, with the id for the next call. <see cref="NodePage"/> and <see cref="PickResult"/> have them.</summary>
/// <param name="Node">What names it in a call.</param>
/// <param name="Parent">The number of the node around it, or 0.</param>
/// <param name="Number">The number of its visual.</param>
/// <param name="Type">The name of its type.</param>
/// <param name="Role">What it is, a name of <see cref="Accessibility.Role"/>. It is text, so that an older reader can get a newer role.</param>
/// <param name="Bounds">Its place in the window.</param>
/// <param name="Line">The node in one line, as <see cref="UINode.ToString"/> writes it.</param>
/// <param name="Actions">What can be done with it, names of <see cref="Accessibility.SemanticActions"/>.</param>
/// <param name="Id">Its <see cref="Visual.Id"/>.</param>
/// <param name="Name">Its name.</param>
/// <param name="Value">Its value. A secret has a dot for each character.</param>
/// <param name="Semantics">The rest of what <see cref="UINode"/> has, when <see cref="TreeQuery.HasSemantics"/> asks for it. The line is empty then.</param>
/// <param name="IsCut">Whether the limit of the snapshot has left out something in it.</param>
public sealed record NodeInfo(
    string Node,
    int Parent,
    int Number,
    string Type,
    string Role,
    Box Bounds,
    string Line,
    string Actions,
    string? Id = null,
    string? Name = null,
    string? Value = null,
    NodeSemantics? Semantics = null,
    bool IsCut = false);

/// <summary>What a program needs of a node and its line does not say in fields. The names are those of <see cref="UINode"/>.</summary>
/// <param name="States">Names of <see cref="Accessibility.SemanticStates"/>.</param>
/// <param name="Toggle">A name of <see cref="Accessibility.SemanticToggle"/>.</param>
/// <param name="IsVisible">Whether a part of it can be seen.</param>
/// <param name="IsSecret">Whether its value is a secret.</param>
/// <param name="Range">Its number.</param>
/// <param name="SelectionStart">Where the part of its text begins that is selected.</param>
/// <param name="SelectionLength">The length of this part.</param>
/// <param name="Position">Its index in a list.</param>
/// <param name="PositionCount">The number of items in this list.</param>
/// <param name="ItemCount">The number of its items.</param>
/// <param name="Help">Its help.</param>
/// <param name="Error">What is wrong with its value.</param>
/// <param name="LabeledBy">The node of its label.</param>
/// <param name="Level">How deep it is in other items of a tree.</param>
/// <param name="ActiveItem">The node of the row to which the keys have gone, in a list that has the keyboard itself.</param>
/// <param name="IsSelectionBackward">Whether the caret is at the start of the part that is selected.</param>
/// <param name="ValueStart">Where the value begins in its text, when the visual tells only a part of a long one. See <see cref="SemanticValuePart"/>.</param>
/// <param name="TextLength">The length of this text.</param>
public sealed record NodeSemantics(
    string? States = null,
    string? Toggle = null,
    bool IsVisible = false,
    bool IsSecret = false,
    NodeRange? Range = null,
    int? SelectionStart = null,
    int? SelectionLength = null,
    int? Position = null,
    int? PositionCount = null,
    int? ItemCount = null,
    string? Help = null,
    string? Error = null,
    string? LabeledBy = null,
    int? Level = null,
    string? ActiveItem = null,
    bool IsSelectionBackward = false,
    int? ValueStart = null,
    int? TextLength = null);

/// <summary>A number in a range, see <see cref="SemanticRange"/>. It is a class as all types here, because the JSON code is compiled again for each value type.</summary>
/// <param name="Value">The number.</param>
/// <param name="Minimum">The smallest one.</param>
/// <param name="Maximum">The largest one.</param>
/// <param name="Step">The size of a step, or 0.</param>
public sealed record NodeRange(double Value, double Minimum, double Maximum, double Step);

/// <summary>Asks about one visual: a node, what is at a place, or the one with the keyboard.</summary>
/// <param name="Node">The node. With a place, or for the keyboard, it only says which window is meant, and is not needed for the only one.</param>
/// <param name="Place">The place in the window, or <see langword="null"/>.</param>
/// <param name="IsFocused">Whether the one with the keyboard is meant. It is without a node and a place, too.</param>
/// <param name="HasLocator">Whether the answer has the <see cref="ProbeResult.Locator"/>.</param>
public sealed record ProbeRequest(string? Node = null, Place? Place = null, bool IsFocused = false, bool HasLocator = false);

/// <summary>What only the running visual knows, the answer of <see cref="IInspectedApp.ProbeAsync"/>: whether it can be used now, and how a test finds it.</summary>
/// <param name="Node">Its node, or <see langword="null"/> when there is none.</param>
/// <param name="IsShown">Whether neither it nor something around it is hidden.</param>
/// <param name="IsEnabled">Whether neither it nor something around it is disabled.</param>
/// <param name="HasPointer">Whether the pointer is over it or something in it.</param>
/// <param name="PointerTarget">The innermost node under the pointer in its window, or <see langword="null"/>.</param>
/// <param name="Window">Its window.</param>
/// <param name="WindowState">The state of its window, names of <see cref="Hosting.WindowState"/>.</param>
/// <param name="Locator">How a test finds it.</param>
/// <param name="WindowCount">The number of windows that are open.</param>
public sealed record ProbeResult(
    string? Node = null,
    bool IsShown = false,
    bool IsEnabled = false,
    bool HasPointer = false,
    string? PointerTarget = null,
    string? Window = null,
    string? WindowState = null,
    NodeLocator? Locator = null,
    int WindowCount = 0);

/// <summary>How a test finds a node: by its role and name, by its id, or as one of several.</summary>
/// <param name="Role">Its role, or <c>None</c> when a person does not perceive it.</param>
/// <param name="Name">Its whole name, or <see langword="null"/> when it has none or a very long one.</param>
/// <param name="Id">Its id, when no other visual has the same.</param>
/// <param name="Index">Its place among those with the same role and name, or with the same role when it has no name.</param>
/// <param name="Count">The number of these.</param>
/// <param name="IsSecret">Whether it is a secret, so nobody writes down what goes into it.</param>
public sealed record NodeLocator(string Role, string? Name, string? Id, int Index, int Count, bool IsSecret);

/// <summary>A rectangle in a window, in its units, such as the place of a node or the part for a picture.</summary>
/// <param name="X">The left side.</param>
/// <param name="Y">The top.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public sealed record Box(double X, double Y, double Width, double Height);

/// <summary>The places in a window for which <see cref="IInspectedApp.PickAsync"/> finds the nodes.</summary>
/// <param name="Places">The places in the window, at most <see cref="MaxPlaces"/>.</param>
/// <param name="Window">The window, or <see langword="null"/> for the only one.</param>
/// <param name="IsVisual">Whether to get the innermost visual, also a panel, and not only what a person perceives.</param>
public sealed record PickRequest(IReadOnlyList<Place> Places, string? Window = null, bool IsVisual = false)
{
    /// <summary>The largest number of places.</summary>
    public const int MaxPlaces = 20;
}

/// <summary>A point in a window, in its units, such as where to click.</summary>
/// <param name="X">The distance from the left side.</param>
/// <param name="Y">The distance from the top.</param>
public sealed record Place(double X, double Y);

/// <summary>The nodes at some places, the answer of <see cref="IInspectedApp.PickAsync"/>.</summary>
/// <param name="Nodes">The topmost node at each place, or <see langword="null"/> outside of the window. Their texts are cut when all together are too long.</param>
public sealed record PickResult(IReadOnlyList<NodeInfo?> Nodes);

/// <summary>The node whose details <see cref="IInspectedApp.GetDetailsAsync"/> returns, and which page of them.</summary>
/// <param name="Node">The node.</param>
/// <param name="Snapshot">The snapshot of the page before, or 0 to look now.</param>
/// <param name="Skip">The number of properties in the pages before.</param>
public sealed record DetailQuery(string Node, long Snapshot = 0, int Skip = 0);

/// <summary>What a developer asks about one node: its layout, its properties and why it looks as it does. The answer of <see cref="IInspectedApp.GetDetailsAsync"/>.</summary>
/// <param name="Snapshot">The snapshot of all pages.</param>
/// <param name="Node">The node.</param>
/// <param name="FullType">Its type with the namespace.</param>
/// <param name="WantedWidth">The width that it asks for, with its margin.</param>
/// <param name="WantedHeight">The height that it asks for, with its margin.</param>
/// <param name="VisibleBounds">The part of its place that can be seen.</param>
/// <param name="Theme">The theme.</param>
/// <param name="Styles">What somebody has set around it, the nearest one first, with the node that has set it. Only the first page has them.</param>
/// <param name="Properties">The properties of this page.</param>
/// <param name="TotalProperties">The number of properties in all pages.</param>
/// <param name="DisabledBy">The node that turns it off, or <see langword="null"/>.</param>
/// <param name="Renderer">What draws it.</param>
/// <param name="CoveredBy">The topmost popup or dialog that lies over it, or <see langword="null"/>. A dialog counts everywhere, because nothing behind it can be used.</param>
/// <param name="Reads">
/// The values that its layout has read, such as those in the text of a label: one source in each line, as in <see cref="PropertyInfo.Origin"/>. Only the
/// first page has them.
/// </param>
/// <param name="Commands">What can be done in the window now, one command in each line, in the first page of a window only.</param>
/// <param name="IsCutOff">Whether a part of its text is not shown, because there is no room for it.</param>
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
    string? Renderer = null,
    string? CoveredBy = null,
    IReadOnlyList<string>? Reads = null,
    IReadOnlyList<string>? Commands = null,
    bool IsCutOff = false);

/// <summary>A property of a node with its value, and what a tool can do with it. <see cref="DetailPage"/> has them.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Type">Its type.</param>
/// <param name="CanSet">Whether <see cref="IInspectedApp.SetPropertyAsync"/> can set it.</param>
/// <param name="CanOverride">Whether <see cref="IInspectedApp.SetPropertyAsync"/> can override it. This is also so for one that follows a function.</param>
/// <param name="IsBound">Whether it follows a state or a function.</param>
/// <param name="IsOverridden">Whether a tool has overridden it.</param>
/// <param name="IsSecret">Whether it is a secret, so its value is not told.</param>
/// <param name="Value">Its value. A long one is cut, and ends with <c>…</c>.</param>
/// <param name="Error">What the function has thrown from which it gets its value.</param>
/// <param name="Origin">Where its value comes from: one source in each line, with what is behind it below, two spaces further to the right.</param>
/// <param name="Default">The value of its declaration when it has another one now that nothing gives it, and <c>null</c> as a text for the value <see langword="null"/>.</param>
/// <param name="Choices">The texts of all values, when there are only a few, such as the names of an enum.</param>
public sealed record PropertyInfo(
    string Name,
    string Type,
    bool CanSet,
    bool CanOverride,
    bool IsBound,
    bool IsOverridden = false,
    bool IsSecret = false,
    string? Value = null,
    string? Error = null,
    string? Origin = null,
    string? Default = null,
    IReadOnlyList<string>? Choices = null)
{
    /// <summary>The largest number of <see cref="Choices"/>. A type with more values does not tell them.</summary>
    public const int MaxChoices = 64;
}

/// <summary>What <see cref="IInspectedApp.CaptureAsync"/> takes a picture of, and how large.</summary>
/// <param name="Node">The window or the node, or <see langword="null"/> for the only window.</param>
/// <param name="Region">The part of the window, or <see langword="null"/>.</param>
/// <param name="Scale">The pixels in one unit, or 0 for those of the window.</param>
/// <param name="ShowNumbers">Whether each node has a frame with its number.</param>
/// <param name="MaxPixels">The largest number of pixels, or 0 for <see cref="DefaultMaxPixels"/>. A larger picture gets a smaller scale.</param>
/// <param name="Padding">The space around a node, or <see langword="null"/> for <see cref="PictureRequest.DefaultPadding"/>.</param>
/// <param name="HasPointers">Whether the pointers of the readers are in it, or <see langword="null"/> for no.</param>
public sealed record CaptureRequest(string? Node = null, Box? Region = null, double Scale = 0, bool ShowNumbers = false, int MaxPixels = 0, double? Padding = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? HasPointers = null)
{
    /// <summary>The largest number of pixels when nobody asks for more.</summary>
    public const int DefaultMaxPixels = 1_500_000;
}

/// <summary>The next part of a picture. <see cref="IInspectedApp.CaptureAsync"/> sends several, because a whole one is too large for a message.</summary>
/// <param name="Data">The next bytes of the PNG.</param>
/// <param name="Info">What the picture shows, in the first part only.</param>
public sealed record CapturePart(ReadOnlyMemory<byte> Data, CaptureInfo? Info = null);

/// <summary>What a picture shows, and how a place in it becomes a place in the window.</summary>
/// <param name="Scene">The scene.</param>
/// <param name="Width">The pixels in a row.</param>
/// <param name="Height">The number of rows.</param>
/// <param name="X">The place in the window of its left side.</param>
/// <param name="Y">The place in the window of its top.</param>
/// <param name="Scale">The pixels in one unit.</param>
/// <param name="IsCut">Whether a part of the target cannot be seen.</param>
/// <param name="Length">The number of bytes of the PNG.</param>
/// <param name="Window">The window.</param>
/// <param name="CoveredBy">The topmost popup or dialog that lies over the target, or <see langword="null"/>. It is in the picture.</param>
public sealed record CaptureInfo(long Scene, int Width, int Height, double X, double Y, double Scale, bool IsCut, int Length, string Window, string? CoveredBy = null);

/// <summary>The ways to do an action: directly, or with the pointer as a person does. See <see cref="ActRequest.Way"/>.</summary>
public static class ActWay
{
    /// <summary>The control does it, as for a screen reader.</summary>
    public const string Direct = "Direct";

    /// <summary>With the pointer and the keyboard, as a person does it. When the pointer does not reach the node, the control does it.</summary>
    public const string Pointer = "Pointer";
}

/// <summary>How fast the pointer goes and a text is written: so that somebody who watches can follow it, or at once.</summary>
public static class InputPace
{
    /// <summary>So that somebody who watches can follow it. This is the default for a reader with a pointer in a window that is seen.</summary>
    public const string Person = "Person";

    /// <summary>In a third of the time.</summary>
    public const string Fast = "Fast";

    /// <summary>The same steps without time between them. This is always so when nobody can see the window.</summary>
    public const string Now = "Now";
}

/// <summary>Which action of which node <see cref="IInspectedApp.ActAsync"/> does.</summary>
/// <param name="Node">The node.</param>
/// <param name="Action">A name of <see cref="Accessibility.SemanticActions"/>.</param>
/// <param name="Value">The value for <see cref="Accessibility.SemanticActions.SetValue"/>.</param>
/// <param name="Way">How to do it, a name in <see cref="ActWay"/>, or <see langword="null"/> for <see cref="ActWay.Direct"/>.</param>
/// <param name="Pace">How fast, a name in <see cref="InputPace"/>, or <see langword="null"/> for the default.</param>
public sealed record ActRequest(
    string Node,
    string Action,
    string? Value = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Way = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Pace = null);

/// <summary>The ways to change a property: <see cref="PropertyRequest.Change"/> has one of them. The names are text and no enum, as all names in this contract.</summary>
public static class PropertyChange
{
    /// <summary>Sets it as code does. A source that can be written, such as a <c>State</c>, gets the value too.</summary>
    public const string Set = "Set";

    /// <summary>Gives it another value for a while, whatever it follows. The source does not hear of it.</summary>
    public const string Override = "Override";

    /// <summary>Ends an override. What <see cref="Set"/> has written stays.</summary>
    public const string Reset = "Reset";
}

/// <summary>Which property of which node <see cref="IInspectedApp.SetPropertyAsync"/> changes, and to what.</summary>
/// <param name="Node">The node.</param>
/// <param name="Property">The name of the property.</param>
/// <param name="Value">The value as text, as <see cref="PropertyInfo.Value"/> shows it.</param>
/// <param name="Change">How to change it, a name in <see cref="PropertyChange"/>.</param>
public sealed record PropertyRequest(string Node, string Property, string? Value = null, string Change = PropertyChange.Set);

/// <summary>What <see cref="InputRequest"/> does with the pointer or the keyboard, such as a click or a text.</summary>
public static class InputKind
{
    /// <summary>Moves the pointer.</summary>
    public const string Hover = "Hover";

    /// <summary>Presses a button of the pointer and lets it go.</summary>
    public const string Click = "Click";

    /// <summary>Presses the left button, moves the pointer, and lets the button go.</summary>
    public const string Drag = "Drag";

    /// <summary>Turns the wheel.</summary>
    public const string Wheel = "Wheel";

    /// <summary>Presses a key and lets it go.</summary>
    public const string Key = "Key";

    /// <summary>Writes a text with the keyboard, one character after the other.</summary>
    public const string Text = "Text";

    /// <summary>Does the steps of <see cref="InputRequest.Steps"/>, one after the other.</summary>
    public const string Steps = "Steps";

    /// <summary>
    /// Gives files to the application. <see cref="InputRequest.Files"/> has their full paths. With a node they are dropped on it, as from another application. Without
    /// one they answer the dialog for files of an application that runs without a window, and no path cancels it.
    /// </summary>
    public const string Files = "Files";
}

/// <summary>What an <see cref="InputStep"/> does, such as pressing the pointer, moving it or waiting.</summary>
public static class InputStepKind
{
    /// <summary>Moves the pointer to a place. A button that is down stays down, so this is a drag.</summary>
    public const string Move = "Move";

    /// <summary>Presses a button and holds it. With a place, the pointer goes there first.</summary>
    public const string Press = "Press";

    /// <summary>Lets a button go. With a place, the pointer goes there first.</summary>
    public const string Release = "Release";

    /// <summary>Presses a button and lets it go. With a place, the pointer goes there first.</summary>
    public const string Click = "Click";

    /// <summary>Presses a key and holds it.</summary>
    public const string KeyDown = "KeyDown";

    /// <summary>Lets a key go.</summary>
    public const string KeyUp = "KeyUp";

    /// <summary>Presses a key and lets it go.</summary>
    public const string Key = "Key";

    /// <summary>Writes a text with the keyboard.</summary>
    public const string Text = "Text";

    /// <summary>Turns the wheel.</summary>
    public const string Wheel = "Wheel";

    /// <summary>Lets time pass, for a long press or a stop over a target.</summary>
    public const string Wait = "Wait";
}

/// <summary>One step of a gesture. The place is a node, a place in a node, a place in the text of a node, or a place in the window.</summary>
/// <param name="Kind">What to do, a name in <see cref="InputStepKind"/>.</param>
/// <param name="Node">The node of the place, or the one that gets the keyboard before a key or a text.</param>
/// <param name="X">With <paramref name="Node"/>: how far from its left side, otherwise the place in the window. Without it, it is the center of the node.</param>
/// <param name="Y">With <paramref name="Node"/>: how far from its top, otherwise the place in the window.</param>
/// <param name="Index">The place before a character of the text of <paramref name="Node"/>, from 0. A larger number is the end of the text.</param>
/// <param name="Button">A name of <see cref="Input.PointerButton"/>, or <see langword="null"/> for the left one.</param>
/// <param name="Key">A name of <see cref="Input.Key"/>, or one of <c>Shift</c>, <c>Control</c>, <c>Alt</c>, <c>AltGr</c> and <c>System</c>.</param>
/// <param name="Modifiers">Names of <see cref="Input.KeyModifiers"/>, with a comma between them, for this step only.</param>
/// <param name="Text">The text to write.</param>
/// <param name="DeltaX">The steps of the wheel to the right.</param>
/// <param name="DeltaY">The steps of the wheel down.</param>
/// <param name="Count">How many times, for a click, a key and the wheel.</param>
/// <param name="Seconds">How long to wait, at most <see cref="MaxSeconds"/>.</param>
public sealed record InputStep(
    string Kind,
    string? Node = null,
    double? X = null,
    double? Y = null,
    int? Index = null,
    string? Button = null,
    string? Key = null,
    string? Modifiers = null,
    string? Text = null,
    double DeltaX = 0,
    double DeltaY = 0,
    int Count = 1,
    double Seconds = 0)
{
    /// <summary>The largest <see cref="Seconds"/>.</summary>
    public const double MaxSeconds = 5;
}

/// <summary>What <see cref="IInspectedApp.InputAsync"/> does with the pointer or the keyboard, as a person would: a click, keys, a text or a whole gesture.</summary>
/// <param name="Kind">What to do, a name in <see cref="InputKind"/>.</param>
/// <param name="Node">
/// The node over whose center the pointer goes, or the window of <paramref name="X"/> and <paramref name="Y"/>. For a key and a text it is the node that gets the
/// keyboard first, or the window whose node with the keyboard is used. It can be left out when only one window is open.
/// </param>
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
/// <param name="Text">The text to write, with at most <see cref="MaxTextLength"/> characters. Lines and tabs are keys.</param>
/// <param name="Steps">
/// The steps of <see cref="InputKind.Steps"/>, at most <see cref="MaxSteps"/>. <paramref name="Node"/> is then the window of places without a node. When a button or a key is still down
/// at the end, the next call of the reader goes on with it. After 10 seconds without one the gesture is canceled.
/// </param>
/// <param name="Pace">How fast, a name in <see cref="InputPace"/>, or <see langword="null"/> for the default.</param>
/// <param name="Pointer">What moves the pointer, a name of <see cref="Input.PointerKind"/>, or <see langword="null"/> for the mouse.</param>
/// <param name="Files">The full paths of <see cref="InputKind.Files"/>.</param>
public sealed record InputRequest(
    string Kind,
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
    string? Button = null,
    string? Text = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<InputStep>? Steps = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Pace = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Pointer = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Files = null)
{
    /// <summary>The largest number of <see cref="Steps"/>.</summary>
    public const int MaxSteps = 200;

    /// <summary>The largest <see cref="Count"/>.</summary>
    public const int MaxCount = 100;

    /// <summary>The largest length of <see cref="Text"/>. Each character is a key, so a long text comes at once with <see cref="Accessibility.SemanticActions.SetValue"/>.</summary>
    public const int MaxTextLength = 1000;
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

/// <summary>What <see cref="IInspectedApp.WaitAsync"/> waits for: a node that comes or goes, or an application at rest.</summary>
/// <param name="Filter">The node, or <see langword="null"/> to wait until the application is at rest.</param>
/// <param name="IsGone">Whether to wait until no node matches.</param>
/// <param name="Seconds">How long at most, up to <see cref="MaxSeconds"/>.</param>
public sealed record WaitQuery(NodeFilter? Filter = null, bool IsGone = false, double Seconds = 10)
{
    /// <summary>The largest <see cref="Seconds"/>.</summary>
    public const double MaxSeconds = 60;
}

/// <summary>Whether it has come or not, the answer of <see cref="IInspectedApp.WaitAsync"/>.</summary>
/// <param name="IsMet">Whether it has happened. Otherwise the time was over.</param>
/// <param name="Scene">The newest scene, as in <see cref="NodePage"/>.</param>
/// <param name="Node">The first node that matches.</param>
/// <param name="HasWaited">Whether it has happened during the wait. Otherwise it was so when the wait began.</param>
public sealed record WaitResult(bool IsMet, string Scene, NodeInfo? Node = null, bool HasWaited = false);

/// <summary>What <see cref="IInspectedApp.ExplainAsync"/> explains: what the frames of a window have cost, or why a node was measured and drawn.</summary>
/// <param name="Node">The node, a window, or <see langword="null"/> for the only window.</param>
/// <param name="Seconds">
/// How far to look back for the frames of a window. Without it this is <see cref="DefaultSeconds"/>, and as many before the last input or action when this was
/// longer ago, because the reader wants to know what came of it.
/// </param>
/// <param name="MaxLines">The largest number of lines of what has led to the frames, or 0 for the default. The newest ones count.</param>
public sealed record ExplainQuery(string? Node = null, double? Seconds = null, int MaxLines = 0)
{
    /// <summary>The time to look back without <see cref="Seconds"/>.</summary>
    public const double DefaultSeconds = 10;

    /// <summary>The largest <see cref="MaxLines"/>.</summary>
    public const int LargestMaxLines = 500;
}

/// <summary>Lines of text for a person or an agent to read: what an application did and why, how it looks, or its last messages.</summary>
/// <param name="Lines">
/// The lines, for a person or an agent. The application writes them, so that an older reader gets what a newer application can tell.
/// </param>
public sealed record Explanation(IReadOnlyList<string> Lines);

/// <summary>Which theme, density, text size or window size <see cref="IInspectedApp.LookAsync"/> tries. What is null stays as it is, or with <paramref name="IsReset"/> as it was before the tools.</summary>
/// <param name="Node">The visual that changes with everything in it, or <see langword="null"/> for the whole application.</param>
/// <param name="Theme">Nocturne, Aubade or Marcato, or its <see cref="ThemeMode"/>.</param>
/// <param name="Accent">A color such as <c>#2F6FED</c>.</param>
/// <param name="Density">A name of <see cref="UI.Density"/>.</param>
/// <param name="TextScale">The size of all texts, from 0.5 to 3.</param>
/// <param name="MotionSpeed">How fast everything moves, see <see cref="MotionSettings.Speed"/>. It is for the whole application.</param>
/// <param name="Direction">A name of <see cref="FlowDirection"/>.</param>
/// <param name="HasReducedMotion">Whether the application moves less, as when a person has asked the system for it. It is for the whole application.</param>
/// <param name="Width">
/// The width of the window in its units. The window is the one with <paramref name="Node"/>, or the only one. The system can refuse it, so the answer tells
/// the size that the window has then.
/// </param>
/// <param name="Height">Its height.</param>
/// <param name="IsReset">Whether to give back first what was there before the changes of a tool. For a node this is its own look, and the size of its window.</param>
public sealed record LookRequest(
    string? Node = null,
    string? Theme = null,
    string? Accent = null,
    string? Density = null,
    double? TextScale = null,
    double? MotionSpeed = null,
    string? Direction = null,
    bool? HasReducedMotion = null,
    double? Width = null,
    double? Height = null,
    bool IsReset = false);

/// <summary>What has changed after an action, an input or a new value, so that the reader need not look at the whole window again.</summary>
/// <param name="IsDone">Whether it was done. A node that is disabled or hidden refuses.</param>
/// <param name="IsQuiet">Whether the application came to rest. Otherwise it still changes or moves something.</param>
/// <param name="Scene">The newest scene, as in <see cref="NodePage"/>.</param>
/// <param name="FirstScene">The scene from before. What came of the action are those after it.</param>
/// <param name="Changes">What has changed in the semantic tree: <c>+</c> is new, <c>-</c> is gone, <c>~</c> is different.</param>
/// <param name="OmittedChanges">The number of changes that are left out.</param>
/// <param name="IsSecret">Whether a text, a key or a value has gone to a secret, or nobody knows where. Then it is written down nowhere.</param>
/// <param name="HasEnded">Whether the application has ended because of it, for example with its last window.</param>
/// <param name="HasMessages">Whether the application has reported an exception or a warning meanwhile, see <see cref="IInspectedApp.GetMessagesAsync"/>.</param>
/// <param name="Way">How it was done, a name in <see cref="ActWay"/>.</param>
/// <param name="Note">What else there is to say in one or two sentences, such as why a gesture has ended early, or <see langword="null"/>.</param>
/// <param name="Message">The beginning of the newest message, when there are some.</param>
/// <param name="Held">The buttons and keys that are still down, or <see langword="null"/>. The next call of the reader goes on with them.</param>
/// <param name="StepsDone">How many steps of a gesture were done, when these are not all.</param>
public sealed record ActResult(bool IsDone, bool IsQuiet, string Scene, string FirstScene, IReadOnlyList<string> Changes, int OmittedChanges, bool IsSecret, bool HasEnded = false, bool HasMessages = false, string? Way = null, string? Note = null, string? Held = null, string? Message = null, int? StepsDone = null);

/// <summary>What the states of <see cref="IInspectedApp.WatchAsync"/> have in them, and how often they come.</summary>
/// <param name="HasPointer">Whether to tell the node under the pointer, and each time that it is another one.</param>
/// <param name="HasFrames">
/// Whether to tell of frames that the window thread makes alone, such as those of a motion. The reader then also gets what it has not asked for when a window or the
/// application ends, see <see cref="AppState.Last"/>.
/// </param>
/// <param name="IsLive">Whether somebody follows the pictures of the application. The states then come up to 25 times a second, and otherwise 4 times.</param>
public sealed record WatchRequest(bool HasPointer = false, bool HasFrames = false, bool IsLive = false);

/// <summary>
/// The state of an application, which <see cref="IInspectedApp.WatchAsync"/> sends when it changes. What is in it is enough to know whether another look is worth it.
/// </summary>
/// <param name="Windows">The windows.</param>
/// <param name="Change">The number of the newest <see cref="ChangeInfo"/>.</param>
/// <param name="Messages">The number of exceptions and warnings since the start, see <see cref="IInspectedApp.GetMessagesAsync"/>.</param>
/// <param name="Frames">The number of frames of all windows since somebody is connected, when the request has asked for it.</param>
/// <param name="PointerTarget">The innermost node under the pointer, when the request has asked for it. It can be in the visual tree only.</param>
/// <param name="Activity">
/// What the UI thread works on, when it does not answer, otherwise <see langword="null"/>. The rest is then as it was before, and there are no windows when
/// nobody has seen them yet.
/// </param>
/// <param name="ActivitySeconds">For how long it has worked on this at least.</param>
/// <param name="Agents">Another number when a reader has come, gone or done something, see <see cref="IInspectedApp.GetAgentsAsync"/>.</param>
/// <param name="Last">
/// A part of the last frames and changes, of a window that has closed or of the application that ends. The rest is then as in the state before.
/// </param>
public sealed record AppState(
    IReadOnlyList<WindowInfo> Windows, long Change, long Messages, long Frames = 0, string? PointerTarget = null, string? Activity = null, double ActivitySeconds = 0, long Agents = 0, LastPage? Last = null);

/// <summary>
/// A part of the last frames and changes of a window that has closed, or of an application that ends: nobody can ask for them any more, so <see cref="AppState.Last"/> sends
/// them.
/// </summary>
/// <param name="Window">The window of the frames.</param>
/// <param name="Frames">
/// Its frames that the reader has not got, or <see langword="null"/>. One that the reader asks for just while the window closes can come twice, with the same number.
/// </param>
/// <param name="Changes">Changes, the oldest one first, or <see langword="null"/>. The reader can have some of them, and an older page can come after a newer one.</param>
/// <param name="IsEnd">
/// Whether the application ends and all is told. The reader leaves the stream now, for which the application waits a short time. When a stream ends without this, the
/// process was killed, or the reader was too slow, and something can be missing.
/// </param>
public sealed record LastPage(string? Window = null, FramePage? Frames = null, IReadOnlyList<ChangeInfo>? Changes = null, bool IsEnd = false);

/// <summary>
/// The window whose frames <see cref="IInspectedApp.GetFramesAsync"/> returns, and where to go on. The numbers come from the page before, and are 0 for the first one.
/// </summary>
/// <param name="Window">The window.</param>
/// <param name="Scenes">See <see cref="FramePage.NextScenes"/>.</param>
/// <param name="Frames">See <see cref="FramePage.NextFrames"/>.</param>
/// <param name="GpuTimes">See <see cref="FramePage.NextGpuTimes"/>.</param>
/// <param name="ShownTimes">See <see cref="FramePage.NextShownTimes"/>.</param>
public sealed record FrameQuery(string Window, long Scenes = 0, long Frames = 0, long GpuTimes = 0, long ShownTimes = 0);

/// <summary>
/// The scenes and frames of a window since the last call, the answer of <see cref="IInspectedApp.GetFramesAsync"/>. All times are whole microseconds, on one clock that begins
/// at any time.
/// </summary>
/// <param name="Now">The time of the answer.</param>
/// <param name="Scenes">What the UI thread has done, the oldest scene first.</param>
/// <param name="Frames">What the window thread has done, the oldest frame first.</param>
/// <param name="GpuTimes">How long the GPU took. The frame can be in another page, before or after this one.</param>
/// <param name="ShownTimes">When the display has shown a frame, in the same way.</param>
/// <param name="NextScenes">Where the next call goes on.</param>
/// <param name="NextFrames">The same for the frames.</param>
/// <param name="NextGpuTimes">The same for the GPU.</param>
/// <param name="NextShownTimes">The same for the display.</param>
/// <param name="HasMore">Whether there is more now, that has no room in this page.</param>
/// <param name="HasLost">Whether something since the last call is not here, because the application keeps only the last 1,000 of each.</param>
public sealed record FramePage(
    long Now,
    IReadOnlyList<SceneInfo> Scenes,
    IReadOnlyList<FrameInfo> Frames,
    IReadOnlyList<FrameTime> GpuTimes,
    IReadOnlyList<FrameTime> ShownTimes,
    long NextScenes,
    long NextFrames,
    long NextGpuTimes,
    long NextShownTimes,
    bool HasMore = false,
    bool HasLost = false);

/// <summary>What the UI thread has done for one scene, and how long each step took. <see cref="FramePage"/> has them.</summary>
/// <param name="Scene">Its number.</param>
/// <param name="End">When it was given to the window thread.</param>
/// <param name="Update">How long all took, without the handlers of an input.</param>
/// <param name="Measure">The part of it for the sizes.</param>
/// <param name="Arrange">The part of it for the places.</param>
/// <param name="Record">The part of it for the drawing.</param>
/// <param name="Rounds">How often the layout has started again, because something has changed during the layout.</param>
/// <param name="Measured">The number of visuals that were measured.</param>
/// <param name="Arranged">The number of visuals that have given places to others.</param>
/// <param name="Recorded">The number of groups that were drawn again.</param>
/// <param name="Groups">The number of all groups in the scene.</param>
/// <param name="Allocated">The bytes that this has allocated.</param>
/// <param name="SlowestGroup">The root of the group whose drawing took the longest time, or <see langword="null"/>.</param>
/// <param name="SlowestTime">This time.</param>
/// <param name="Input">What has led to it, a name of <see cref="Input.InputEventKind"/> or <c>Text</c>, or <see langword="null"/> without an input.</param>
/// <param name="InputTime">When this input came.</param>
/// <param name="HandlerStart">When its handlers began.</param>
/// <param name="Handlers">How long all handlers took.</param>
public sealed record SceneInfo(
    long Scene,
    long End,
    long Update,
    long Measure,
    long Arrange,
    long Record,
    int Rounds,
    int Measured,
    int Arranged,
    int Recorded,
    int Groups,
    long Allocated,
    string? SlowestGroup = null,
    long SlowestTime = 0,
    string? Input = null,
    long InputTime = 0,
    long HandlerStart = 0,
    long Handlers = 0);

/// <summary>What the window thread has done for one frame, and how long each step took. <see cref="FramePage"/> has them.</summary>
/// <param name="Frame">Its number, which is only the key of its times. That of a popup with a window of its own is very large.</param>
/// <param name="Scene">The scene that it shows. Several frames show the same one while something moves.</param>
/// <param name="End">When it was given to the window system.</param>
/// <param name="Draw">How long the drawing took.</param>
/// <param name="Present">How long it took after this until <paramref name="End"/>.</param>
/// <param name="Interval">The time between two pictures of the display, or 0 when nobody knows it.</param>
/// <param name="Allocated">The bytes that this has allocated.</param>
/// <param name="IsShown">Whether the window system has taken it. Otherwise nobody can see the window, or its size was old.</param>
/// <param name="IsMoving">Whether something moves after it, so that the next one should come directly.</param>
/// <param name="MissesRows">Whether a list was scrolled to where it had no rows yet.</param>
/// <param name="IsOfPopup">Whether it is that of a popup with a window of its own.</param>
/// <param name="DrawnPixels">The number of pixels that were drawn, or 0 when nobody knows it.</param>
/// <param name="WindowPixels">The number of pixels of the window, or 0.</param>
/// <param name="DrawCalls">The number of calls to the GPU.</param>
public sealed record FrameInfo(
    long Frame,
    long Scene,
    long End,
    long Draw,
    long Present,
    long Interval,
    long Allocated,
    bool IsShown,
    bool IsMoving = false,
    bool MissesRows = false,
    bool IsOfPopup = false,
    long DrawnPixels = 0,
    long WindowPixels = 0,
    int DrawCalls = 0);

/// <summary>A time that is known only after its frame has been sent, such as that of the GPU. <see cref="FramePage"/> has them.</summary>
/// <param name="Frame">The <see cref="FrameInfo.Frame"/>.</param>
/// <param name="Time">The time.</param>
public sealed record FrameTime(long Frame, long Time);

/// <summary>Which changes <see cref="IInspectedApp.GetChangesAsync"/> returns: the new ones, or those that have led to a scene.</summary>
/// <param name="After">The <see cref="ChangeInfo.Number"/> of the last one that the reader knows, or 0.</param>
/// <param name="Window">The window of a scene.</param>
/// <param name="Scene">With a window, the scene: the answer has what has led to it, and the scene itself. Without a window it has all changes.</param>
public sealed record ChangeQuery(long After = 0, string? Window = null, long Scene = 0);

/// <summary>Some of the changes that the application has written down, the answer of <see cref="IInspectedApp.GetChangesAsync"/>.</summary>
/// <param name="Changes">The changes, the oldest one first.</param>
/// <param name="Oldest">The number of the oldest change that the application still has. It keeps the last 1,000.</param>
/// <param name="HasMore">Whether there are more. Ask again with the last number.</param>
public sealed record ChangePage(IReadOnlyList<ChangeInfo> Changes, long Oldest, bool HasMore = false);

/// <summary>One entry of a <see cref="ChangePage"/>: something that has happened and what has caused it, with the names of <see cref="ChangeEntry"/>.</summary>
/// <param name="Number">Its number.</param>
/// <param name="Cause">The number of what has caused it, or 0 when nobody knows it.</param>
/// <param name="Kind">A name of <see cref="ChangeKind"/>.</param>
/// <param name="Subject">The type of the visual or the object, and for a value of the application its name.</param>
/// <param name="Target">The node, or <see langword="null"/> for a value of the application.</param>
/// <param name="Window">The number of its window, or 0.</param>
/// <param name="Id">The id of the visual.</param>
/// <param name="Name">The name of the input, the action or the property.</param>
/// <param name="OldValue">The value before, or <see langword="null"/>. A long one is cut.</param>
/// <param name="NewValue">The value after it.</param>
/// <param name="IsSecret">Whether the values are a secret, and not told.</param>
/// <param name="Run">What runs again, a name of <see cref="RunKind"/>.</param>
/// <param name="Writer">What has written the value, a name of <see cref="RunKind"/>.</param>
/// <param name="WriterTarget">The node of the writer.</param>
/// <param name="IsRepeat">Whether a part of the layout runs a second time.</param>
/// <param name="Visuals">The number of visuals in a group that was drawn.</param>
/// <param name="Scene">The number of the scene.</param>
/// <param name="Time">For a scene the microseconds since the first change.</param>
public sealed record ChangeInfo(
    long Number,
    long Cause,
    string Kind,
    string Subject,
    string? Target = null,
    int Window = 0,
    string? Id = null,
    string? Name = null,
    string? OldValue = null,
    string? NewValue = null,
    bool IsSecret = false,
    string? Run = null,
    string? Writer = null,
    string? WriterTarget = null,
    bool IsRepeat = false,
    int Visuals = 0,
    long Scene = 0,
    long Time = 0);

/// <summary>The JSON of <see cref="IInspectedApp"/>, without reflection.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(AppInfo))]
[JsonSerializable(typeof(TreeQuery))]
[JsonSerializable(typeof(NodePage))]
[JsonSerializable(typeof(PickRequest))]
[JsonSerializable(typeof(PickResult))]
[JsonSerializable(typeof(DetailQuery))]
[JsonSerializable(typeof(DetailPage))]
[JsonSerializable(typeof(CaptureRequest))]
[JsonSerializable(typeof(CapturePart))]
[JsonSerializable(typeof(ActRequest))]
[JsonSerializable(typeof(AgentRequest))]
[JsonSerializable(typeof(AgentInfo))]
[JsonSerializable(typeof(AgentList))]
[JsonSerializable(typeof(CellQuery))]
[JsonSerializable(typeof(CellPage))]
[JsonSerializable(typeof(PropertyRequest))]
[JsonSerializable(typeof(InputRequest))]
[JsonSerializable(typeof(WaitQuery))]
[JsonSerializable(typeof(WaitResult))]
[JsonSerializable(typeof(ExplainQuery))]
[JsonSerializable(typeof(Explanation))]
[JsonSerializable(typeof(LookRequest))]
[JsonSerializable(typeof(ActResult))]
[JsonSerializable(typeof(ProbeRequest))]
[JsonSerializable(typeof(ProbeResult))]
[JsonSerializable(typeof(WatchRequest))]
[JsonSerializable(typeof(AppState))]
[JsonSerializable(typeof(FrameQuery))]
[JsonSerializable(typeof(FramePage))]
[JsonSerializable(typeof(ChangeQuery))]
[JsonSerializable(typeof(ChangePage))]
public sealed partial class InspectedAppJson : JsonSerializerContext;
