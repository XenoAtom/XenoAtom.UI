// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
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
    public bool IsEnabled => (States & SemanticStates.Disabled) == 0;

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

    /// <summary>Scrolls what is around it, until it can be seen.</summary>
    /// <exception cref="TestFailedException">Nothing around it scrolls, or it is not there.</exception>
    public void ScrollIntoView() => Perform(SemanticActions.ScrollIntoView);

    /// <summary>Moves the pointer to its center.</summary>
    /// <exception cref="TestFailedException">It cannot be seen there, something covers it, or it is not there.</exception>
    public void Hover() => MovePointerToCenter();

    /// <summary>Moves the pointer to its center, presses the left button and lets it go.</summary>
    /// <exception cref="TestFailedException">It cannot be seen there, something covers it, or it is not there.</exception>
    public void Click() => Click(PointerButton.Left, count: 1);

    /// <summary>Clicks twice, without time between the clicks.</summary>
    /// <exception cref="TestFailedException">It cannot be seen there, something covers it, or it is not there.</exception>
    public void DoubleClick() => Click(PointerButton.Left, count: 2);

    /// <summary>Clicks with the button for a menu.</summary>
    /// <exception cref="TestFailedException">It cannot be seen there, something covers it, or it is not there.</exception>
    public void RightClick() => Click(PointerButton.Right, count: 1);

    /// <summary>Presses the left button over its center, moves the pointer to the center of another visual, and lets the button go.</summary>
    /// <param name="target">The other visual, in the same window.</param>
    /// <exception cref="ArgumentNullException"><paramref name="target"/> is <see langword="null"/>.</exception>
    /// <exception cref="TestFailedException">One of them cannot be seen or is not there, or something covers this one.</exception>
    public void DragTo(TestNode target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.FindWindow() != FindWindow())
        {
            throw new TestFailedException($"{target} is in another window than {this}.");
        }

        DragTo(target.GetVisibleCenter());
    }

    /// <summary>Presses the left button over its center, moves the pointer, and lets the button go.</summary>
    /// <param name="position">The place in the window where the button goes up.</param>
    /// <exception cref="TestFailedException">It cannot be seen, something covers it, or it is not there.</exception>
    public void DragTo(PointF64 position)
    {
        var (window, start) = MovePointerToCenter();
        SendPointer(window, InputEventKind.PointerPressed, start, PointerButton.Left, PointerButtons.Left);

        // A person does not jump, and what starts a drag waits for a small way.
        const int steps = 4;
        for (var i = 1; i <= steps; i++)
        {
            var place = new PointF64(start.X + (position.X - start.X) * i / steps, start.Y + (position.Y - start.Y) * i / steps);
            SendPointer(window, InputEventKind.PointerMoved, place, PointerButton.None, PointerButtons.Left);
        }

        SendPointer(window, InputEventKind.PointerReleased, position, PointerButton.Left, PointerButtons.None);
    }

    /// <summary>Turns the wheel with the pointer over its center.</summary>
    /// <param name="x">The steps to the right end of the content.</param>
    /// <param name="y">The steps to the lower end of the content.</param>
    /// <exception cref="TestFailedException">It cannot be seen there, something covers it, or it is not there.</exception>
    public void Wheel(double x, double y)
    {
        var (window, center) = MovePointerToCenter();
        _driver.Send(window, new InputEvent
        {
            Kind = InputEventKind.PointerScrolled,
            Position = center,
            Scroll = new ScrollDelta(x, y) { Source = ScrollSource.Wheel },
        });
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

    private NodeRef FindWindow() => FindWindow(Target);

    private NodeRef FindWindow(NodeRef target) => _driver.Capture(new SnapshotOptions { Target = target, MaxNodes = 1 }).Windows[0].Target;

    private void Perform(SemanticActions action, string? value = null)
    {
        var node = Node;
        if ((node.Actions & action) == 0)
        {
            throw new TestFailedException($"{node} does not have the action {action}. It has: {node.Actions}.");
        }

        if ((node.States & SemanticStates.Disabled) != 0)
        {
            throw new TestFailedException($"{node} is disabled, so {action} does nothing.");
        }

        if (!_driver.Perform(node.Target, action, value))
        {
            throw new TestFailedException(value is null ? $"{node} has refused {action}." : $"{node} has refused {action} with \"{value}\".");
        }
    }

    private void Click(PointerButton button, int count)
    {
        var (window, center) = MovePointerToCenter();
        var held = button == PointerButton.Right ? PointerButtons.Right : PointerButtons.Left;
        for (var i = 0; i < count; i++)
        {
            SendPointer(window, InputEventKind.PointerPressed, center, button, held);
            SendPointer(window, InputEventKind.PointerReleased, center, button, PointerButtons.None);
        }
    }

    private void SendPointer(NodeRef window, InputEventKind kind, PointF64 position, PointerButton button, PointerButtons held)
        => _driver.Send(window, new InputEvent { Kind = kind, Position = position, Button = button, HeldButtons = held });

    /// <summary>Moves the pointer as a person does, who only goes to what can be seen.</summary>
    private (NodeRef Window, PointF64 Center) MovePointerToCenter()
    {
        var node = Node;
        if (!IsCenterInWindow(node) && (node.Actions & SemanticActions.ScrollIntoView) != 0)
        {
            ScrollIntoView();
        }

        var center = GetVisibleCenter();
        var window = FindWindow();
        Move(center);

        // What the pointer has shown or enlarged can have moved the control.
        if (GetVisibleCenter() is var moved && moved != center)
        {
            center = moved;
            Move(center);
        }

        VerifyIsNotCovered(window, center);
        return (window, center);

        void Move(PointF64 position) => _driver.Send(window, new InputEvent { Kind = InputEventKind.PointerMoved, Position = position });
    }

    private PointF64 GetVisibleCenter()
    {
        var node = FindNode();
        return IsCenterInWindow(node)
            ? node.Bounds.Center
            : throw new TestFailedException(string.Create(CultureInfo.InvariantCulture, $"The center of {this} is not in its window: its bounds are {node.Bounds}. The tree:\n{NodeQuery.WriteTree(_driver, FindWindow(node.Target), SnapshotTree.Semantic)}"));
    }

    private bool IsCenterInWindow(in UINode node)
    {
        var size = _driver.Capture(new SnapshotOptions { Target = node.Target, MaxNodes = 1 }).Windows[0].Size;
        var center = node.Bounds.Center;
        return node.IsVisible && center.X >= 0 && center.Y >= 0 && center.X < size.Width && center.Y < size.Height;
    }

    /// <summary>
    /// What has the pointer is this visual, one in it, or one around it: a text does not take the pointer, and the button with the text does. Nothing has
    /// it over a panel, or while another visual holds the pointer.
    /// </summary>
    private void VerifyIsNotCovered(NodeRef window, PointF64 center)
    {
        var target = Target;
        var over = _driver.GetPointerTarget(window);
        if (over.IsNone || over == target)
        {
            return;
        }

        var tree = NodeQuery.Capture(_driver, window, SnapshotTree.Visual);
        if (!IsAround(target, over) && !IsAround(over, target) && tree.TryGetNode(over.Number, out var cover))
        {
            throw new TestFailedException(string.Create(CultureInfo.InvariantCulture, $"{cover} covers {this} at {center.X},{center.Y}. The tree:\n{NodeQuery.WriteTree(_driver, window, SnapshotTree.Visual)}"));
        }

        bool IsAround(NodeRef outer, NodeRef inner)
        {
            for (var number = inner.Number; tree.TryGetNode(number, out var node); number = node.Parent)
            {
                if (node.Parent == outer.Number)
                {
                    return true;
                }
            }

            return false;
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
