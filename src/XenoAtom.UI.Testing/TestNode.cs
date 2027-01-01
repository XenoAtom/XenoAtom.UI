// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Testing;

/// <summary>A visual that a test looks for.</summary>
/// <remarks>
/// It is a question and not an answer: each property and each method looks for the visual again. So a test can keep it while the application changes,
/// and it always tells how things are now. The test fails when there is no match any more, or more than one.
/// </remarks>
public class TestNode : TestScope
{
    // What lies above a window. The visual to which it belongs is around it in the tree, and not on the screen.
    private const string LayerType = "Layer";

    private readonly ITestDriver _driver;
    private readonly TestScope? _around;
    private readonly NodeQuery _query;

    internal TestNode(ITestDriver driver, TestScope? around, NodeQuery query) => (_driver, _around, _query) = (driver, around, query);

    /// <summary>Gets all that is known about the visual now.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public UINode Node
    {
        get
        {
            var found = FindNode();

            // The tree of all visuals does not know that the text in a button is its name. A panel is only there.
            foreach (var node in NodeQuery.Capture(_driver, found.Target, SnapshotTree.Semantic).Nodes)
            {
                if (node.Target == found.Target)
                {
                    return node;
                }
            }

            return found;
        }
    }

    /// <summary>Gets the value by which <see cref="AppInspector"/> knows the visual.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public NodeRef Target => FindNode().Target;

    /// <summary>Gets the number of the visual. It stays the same while the visual lives, and no other one gets it.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public int Number => Target.Number;

    /// <summary>Gets what it is.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public Role Role => Node.Role;

    /// <summary>Gets the name, or <see langword="null"/>.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public string? Name => Node.Name;

    /// <summary>Gets the value, or <see langword="null"/>.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public string? Value => Node.Value;

    /// <summary>Gets what is wrong with the value, or <see langword="null"/>.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public string? Error => Node.Error;

    /// <summary>Gets what helps to use it, or <see langword="null"/>.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public string? Help => Node.Help;

    /// <summary>Gets the states.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public SemanticStates States => Node.States;

    /// <summary>Gets the place in the window.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public RectF64 Bounds => FindNode().Bounds;

    /// <summary>Gets whether it can be used.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public bool IsEnabled => _driver.IsEnabled(Target);

    /// <summary>Gets whether a part of it is inside of the window. Something else can still cover it.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public bool IsVisible => FindNode().IsVisible;

    /// <summary>Gets whether it has the keyboard.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public bool IsFocused => (States & SemanticStates.Focused) != 0;

    /// <summary>Gets whether it is on, such as a check box. It is not when it is <see cref="SemanticToggle.Mixed"/>.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public bool IsChecked => Node.Toggle == SemanticToggle.On;

    /// <summary>Gets whether it is chosen, such as an item of a list.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public bool IsSelected => (States & SemanticStates.Selected) != 0;

    private protected override ITestDriver Driver => _driver;

    internal override string? Description => _around?.Description is { } around ? $"{_query} in {around}" : _query.ToString();

    /// <summary>Presses it as a screen reader does, without a pointer. <see cref="Click()"/> uses the pointer.</summary>
    /// <exception cref="TestFailedException">It cannot be pressed now, or it is not there.</exception>
    public void Press() => Perform(SemanticActions.Press);

    /// <summary>Gives it the keyboard.</summary>
    /// <exception cref="TestFailedException">It cannot have the keyboard now, or it is not there.</exception>
    public void Focus() => Perform(SemanticActions.Focus);

    /// <summary>Gives it a value, such as the text of a field.</summary>
    /// <param name="value">The value. It replaces the one that is there.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">It does not take the value now, or it is not there.</exception>
    public void Fill(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Perform(SemanticActions.SetValue, value);
    }

    /// <summary>Goes to an item of a list, also to one that is scrolled away.</summary>
    /// <param name="index">The index of the item.</param>
    /// <exception cref="TestFailedException">It is no list with this item, or it is not there.</exception>
    public void GoToItem(int index) => Perform(SemanticActions.GoToItem, index.ToString(CultureInfo.InvariantCulture));

    /// <summary>Goes to a cell of a <see cref="CellGrid"/>, also to one that is scrolled away. It is the one that <see cref="TestScope.Find(Role)"/> finds with <see cref="Role.Cell"/> then.</summary>
    /// <param name="row">The row.</param>
    /// <param name="column">The column.</param>
    /// <exception cref="TestFailedException">It is no grid with this cell, or it is not there.</exception>
    public void GoToCell(int row, int column) => Perform(SemanticActions.GoToItem, string.Create(CultureInfo.InvariantCulture, $"{row},{column}"));

    /// <summary>Gets the text of a cell of a <see cref="CellGrid"/> or a <see cref="DataGrid{T, TKey}"/>, also of one that is scrolled away. Nothing is scrolled for it.</summary>
    /// <param name="row">The row, or in a data grid the index of the item.</param>
    /// <param name="column">The column. In a data grid only the visible ones count.</param>
    /// <returns>The text, or <see langword="null"/> while the app has not loaded it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A number is negative.</exception>
    /// <exception cref="TestFailedException">It is no grid with this cell, or it is not there.</exception>
    public string? GetCellText(int row, int column)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        var node = FindNode();
        var cells = _driver.GetCells(node.Target, new CellRange(row, column, 1, 1)) ?? throw new TestFailedException($"{node} is no grid whose cells have texts.");
        return cells.Range.IsEmpty ? throw new TestFailedException($"{node} has {cells.RowCount} rows and {cells.ColumnCount} columns, and no cell {row}, {column}.") : cells.Rows[0].Texts[0];
    }

    /// <summary>Turns it on or off.</summary>
    /// <exception cref="TestFailedException">It cannot be turned on or off now, or it is not there.</exception>
    public void Toggle() => Perform(SemanticActions.Toggle);

    /// <summary>Chooses it.</summary>
    /// <exception cref="TestFailedException">It cannot be chosen now, or it is not there.</exception>
    public void Select() => Perform(SemanticActions.Select);

    /// <summary>Shows what is in it.</summary>
    /// <exception cref="TestFailedException">It cannot be opened now, or it is not there.</exception>
    public void Expand() => Perform(SemanticActions.Expand);

    /// <summary>Hides what is in it.</summary>
    /// <exception cref="TestFailedException">It cannot be closed now, or it is not there.</exception>
    public void Collapse() => Perform(SemanticActions.Collapse);

    /// <summary>Makes its number one step larger.</summary>
    /// <exception cref="TestFailedException">It has no number or is disabled, or it is not there.</exception>
    public void Increase() => Perform(SemanticActions.Increase);

    /// <summary>Makes its number one step smaller.</summary>
    /// <exception cref="TestFailedException">It has no number or is disabled, or it is not there.</exception>
    public void Decrease() => Perform(SemanticActions.Decrease);

    /// <summary>Opens its menu.</summary>
    /// <exception cref="TestFailedException">It has none or is disabled, or it is not there.</exception>
    public void ShowMenu() => Perform(SemanticActions.ShowMenu);

    /// <summary>Closes it, such as a dialog or a menu, without a choice.</summary>
    /// <exception cref="TestFailedException">It cannot be closed so, or it is not there.</exception>
    public void Dismiss() => Perform(SemanticActions.Dismiss);

    /// <summary>Scrolls what is around it, until it can be seen.</summary>
    /// <exception cref="TestFailedException">Nothing around it scrolls, or it is not there.</exception>
    public void ScrollIntoView() => Perform(SemanticActions.ScrollIntoView);

    /// <summary>Moves the pointer to its center. When it can be pressed or changed, it has to get the pointer there.</summary>
    /// <exception cref="TestFailedException">It cannot be seen there, something covers it, or it is not there.</exception>
    public void Hover() => MovePointerToCenter(needsPointer: (Node.Actions & ~SemanticActions.Focus) != 0);

    /// <summary>Moves the pointer to a place in it. A button that is down stays down, see <see cref="TestApplication.PointerDown()"/>, so this is a drag then.</summary>
    /// <param name="placeInNode">The place, from its left top. It can also be outside of it.</param>
    /// <exception cref="TestFailedException">It is not there.</exception>
    public void Hover(PointF64 placeInNode)
    {
        _driver.Turn();
        _driver.MovePointer(FindWindow(), GetPlaceInWindow(placeInNode));
    }

    /// <summary>Moves the pointer to a place in the text that it shows, to select a part of the text with the button down.</summary>
    /// <param name="index">The number of characters before the place. A larger number than there are means the end.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative.</exception>
    /// <exception cref="TestFailedException">It is not there, or shows no text that can be selected.</exception>
    public void HoverText(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        _driver.Turn();
        _driver.MovePointerToText(Target, index);
    }

    /// <summary>Moves the pointer to its center, presses the left button and lets it go.</summary>
    /// <exception cref="TestFailedException">It cannot be seen there, something covers it, or it is not there.</exception>
    public void Click() => Click(PointerButton.Left, count: 1);

    /// <summary>Clicks twice, without time between the clicks. What the first one opens at this place gets the second one, as for a person.</summary>
    /// <exception cref="TestFailedException">It cannot be seen there, something covers it, or it is not there.</exception>
    public void DoubleClick() => Click(PointerButton.Left, count: 2);

    /// <summary>Clicks with the button for a menu.</summary>
    /// <exception cref="TestFailedException">It cannot be seen there, something covers it, or it is not there.</exception>
    public void RightClick() => Click(PointerButton.Right, count: 1);

    /// <summary>Presses the left button over its center, moves the pointer to the center of another visual, and lets the button go.</summary>
    /// <param name="target">The other visual. In a <see cref="TestApplication"/> it can be in another window.</param>
    /// <exception cref="ArgumentNullException"><paramref name="target"/> is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">One of them cannot be seen or is not there, or something covers this one.</exception>
    public void DragTo(TestNode target)
    {
        ArgumentNullException.ThrowIfNull(target);
        Drag(window =>
        {
            var (other, center) = target.GetVisiblePlace();
            return other == window ? center : _driver.GetPlace(window, other, center);
        });
    }

    /// <summary>Presses the left button over its center, moves the pointer, and lets the button go.</summary>
    /// <param name="placeInNode">The place where the button goes up, from the left top that the visual has before the drag. It can also be outside of it.</param>
    /// <exception cref="TestFailedException">It cannot be seen, something covers it, or it is not there.</exception>
    public void DragTo(PointF64 placeInNode) => Drag(_ => GetPlaceInWindow(placeInNode));

    /// <summary>Turns the wheel with the pointer over its center.</summary>
    /// <param name="x">The steps to the right end of the content.</param>
    /// <param name="y">The steps to the lower end of the content.</param>
    /// <exception cref="TestFailedException">It cannot be seen there, something covers it, or it is not there.</exception>
    public void Wheel(double x, double y)
    {
        var (window, center) = MovePointerToCenter(needsPointer: true);
        _driver.Wheel(window, center, x, y);
    }

    /// <summary>Draws it with some room around it, without a GPU.</summary>
    /// <returns>The picture, in pixels of the display.</returns>
    /// <exception cref="TestFailedException">There is no match, more than one, or nothing of it can be seen.</exception>
    public Bitmap Capture() => Capture(new CaptureOptions());

    /// <summary>Draws it with options, without a GPU.</summary>
    /// <param name="options">The scale, the part and the masks.</param>
    /// <returns>The picture.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A number of the options makes no sense, or the picture would be too large.</exception>
    /// <exception cref="NotSupportedException">The options ask for secrets, and the application runs in another process.</exception>
    /// <exception cref="TestFailedException">There is no match, more than one, or nothing of it can be seen.</exception>
    public Bitmap Capture(CaptureOptions options) => Render(options, Target);

    /// <summary>Gets what the test looks for.</summary>
    /// <returns>Such as <c>Button "Save" in Window "Notes"</c>.</returns>
    public override string ToString() => Description!;

    internal void Verify() => FindNode();

    internal TestNode<T> As<T>() where T : Visual => new(_driver, _around, _query);

    internal override NodeRef GetTarget() => Target;

    private UINode FindNode()
    {
        var scope = _around is null ? default : _around.GetTarget();
        return _query.FindOne(_driver, scope, _around?.Description);
    }

    private PointF64 GetPlaceInWindow(PointF64 placeInNode)
    {
        var bounds = FindNode().Bounds;
        return new PointF64(bounds.Left + placeInNode.X, bounds.Top + placeInNode.Y);
    }

    private NodeRef FindWindow() => FindWindow(Target);

    private NodeRef FindWindow(NodeRef target) => _driver.Capture(new SnapshotOptions { Target = target, MaxNodes = 1 }).Windows[0].Target;

    private void Perform(SemanticActions action, string? value = null)
    {
        var node = Node;
        if ((node.Actions & action) == 0)
        {
            throw new TestFailedException($"{node} does not have the action {action}. It has: {node.Actions}.");
        }

        // What cannot be used can still be looked at.
        if ((node.States & SemanticStates.Disabled) != 0 && action != SemanticActions.ScrollIntoView)
        {
            throw new TestFailedException($"{node} is disabled, so {action} does nothing.");
        }

        if (!_driver.Perform(node.Target, action, value))
        {
            throw new TestFailedException(value is null ? $"{node} has refused {action}." : $"{node} has refused {action} with {(node.IsSecret ? "the secret" : $"\"{value}\"")}.");
        }
    }

    /// <summary>Finds the end of the way when the pointer is over the start: until then the layout can change.</summary>
    private void Drag(Func<NodeRef, PointF64> getEnd)
    {
        var (window, start) = MovePointerToCenter(needsPointer: true);
        _driver.Drag(window, start, getEnd(window));
    }

    private void Click(PointerButton button, int count)
    {
        var (window, center) = MovePointerToCenter(needsPointer: true);
        _driver.Click(window, center, button, count);
    }

    /// <summary>Moves the pointer as a person does, who only goes to what can be seen.</summary>
    /// <param name="needsPointer">Whether it is a failure when nothing takes the pointer there.</param>
    private (NodeRef Window, PointF64 Center) MovePointerToCenter(bool needsPointer)
    {
        // The test can have opened a window or changed a value itself, and a person sees the result before the hand moves.
        _driver.Turn();
        var node = Node;
        if (!IsCenterVisible(node) && (node.Actions & SemanticActions.ScrollIntoView) != 0)
        {
            ScrollIntoView();
        }

        // What the pointer shows or enlarges can move the control.
        const int maxMoves = 10;
        var window = FindWindow();
        var center = GetVisibleCenter();
        for (var i = 0; i < maxMoves; i++)
        {
            _driver.MovePointer(window, center);
            var moved = GetVisibleCenter();
            if (moved == center)
            {
                if (!_driver.IsPointerDown)
                {
                    // During a drag, what was pressed keeps the pointer.
                    VerifyHasPointer(window, center, needsPointer);
                }

                return (window, center);
            }

            center = moved;
        }

        throw new TestFailedException($"{this} does not rest: it moves away each time the pointer comes to it.");
    }

    /// <summary>Gets the window and the center of what a user can point at.</summary>
    internal (NodeRef Window, PointF64 Center) GetVisiblePlace() => (FindWindow(), GetVisibleCenter());

    private PointF64 GetVisibleCenter()
    {
        var node = FindNode();
        var window = FindWindow(node.Target);
        if ((_driver.GetState(window) & (WindowState.Hidden | WindowState.Covered)) is not 0 and var state)
        {
            throw new TestFailedException($"Nobody can point at {this}: the state of its window is {state}.");
        }

        if (!IsCenterVisible(node))
        {
            throw new TestFailedException(string.Create(CultureInfo.InvariantCulture, $"The center of {this} is not in its window, or it is cut off by what is around it: its bounds are {node.Bounds}. The tree:\n{NodeQuery.WriteTree(_driver, window, SnapshotTree.Semantic)}"));
        }

        return node.Bounds.Center;
    }

    /// <summary>Asks for a picture of the center, which knows the window and everything that cuts something off.</summary>
    private bool IsCenterVisible(in UINode node)
    {
        const double size = .01;
        var center = node.Bounds.Center;
        return node.IsVisible
            && _driver.Render(new PictureRequest { Target = node.Target, Region = RectF64.FromSize(center.X - size / 2, center.Y - size / 2, size, size) }).IsReady;
    }

    /// <summary>
    /// What has the pointer is this visual, one in it, or one around it: a text does not take the pointer, and the button with the text does. A menu or a
    /// dialog is not in the visual to which it belongs.
    /// </summary>
    private void VerifyHasPointer(NodeRef window, PointF64 center, bool needsPointer)
    {
        var target = Target;
        if (_driver.HasPointer(target))
        {
            return;
        }

        var over = _driver.GetPointerTarget(window);
        if (over.IsNone)
        {
            if (needsPointer)
            {
                throw new TestFailedException(string.Create(CultureInfo.InvariantCulture, $"Nothing takes the pointer over {this} at {center.X},{center.Y}. Another control holds it, a dialog has to be answered first, or nothing there is made for the pointer. The tree:\n{NodeQuery.WriteTree(_driver, scope: default, SnapshotTree.Visual)}"));
            }

            return;
        }

        var tree = NodeQuery.Capture(_driver, window, SnapshotTree.Visual);
        for (var number = target.Number; tree.TryGetNode(number, out var node) && node.Type != LayerType; number = node.Parent)
        {
            if (node.Target == over)
            {
                return;
            }
        }

        if (tree.TryGetNode(over.Number, out var cover))
        {
            throw new TestFailedException(string.Create(CultureInfo.InvariantCulture, $"{cover} covers {this} at {center.X},{center.Y}. The tree:\n{NodeQuery.WriteTree(_driver, window, SnapshotTree.Visual)}"));
        }
    }
}

/// <summary>A visual of a known type that a test looks for.</summary>
/// <typeparam name="T">The type of the visual.</typeparam>
public sealed class TestNode<T> : TestNode where T : Visual
{
    internal TestNode(ITestDriver driver, TestScope? around, NodeQuery query) : base(driver, around, query)
    {
    }

    /// <summary>Gets the visual itself. A test of a control uses it, a test of an application does not need it.</summary>
    /// <exception cref="TestFailedException">There is no match, or more than one.</exception>
    public T Visual => (T)Driver.GetVisual(Target)!;
}
