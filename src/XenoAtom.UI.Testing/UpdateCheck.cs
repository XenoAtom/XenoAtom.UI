// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Testing;

/// <summary>Listens as a screen reader does, and looks whether the first tree with all updates is the one that is there now.</summary>
internal sealed class UpdateCheck : IDisposable
{
    // A place comes from a sum on the one side and from another one on the other.
    private const double Tolerance = 1e-6;

    private readonly AppInspector _inspector;
    private readonly IDisposable _listening;
    private readonly Dictionary<int, SemanticTree> _trees = [];

    public UpdateCheck(AppInspector inspector)
    {
        _inspector = inspector;
        _listening = inspector.Semantics.Listen(Apply);
    }

    /// <summary>Gets the number of updates until now.</summary>
    public int UpdateCount { get; private set; }

    /// <summary>Compares a window. Call it after the end of a turn.</summary>
    /// <param name="window">The window.</param>
    /// <param name="isMoving">Whether something is on its way. Then a snapshot does not know yet what can be seen at the end.</param>
    /// <exception cref="TestFailedException">Something has changed, and no update has told it.</exception>
    public void Verify(Window window, bool isMoving)
    {
        var target = _inspector.GetNode(window);
        var expected = _inspector.Capture(new SnapshotOptions { Target = target, MaxNodes = int.MaxValue, MaxTextLength = int.MaxValue });
        if (!_trees.TryGetValue(target.Number, out var tree))
        {
            throw new TestFailedException($"No update has told a screen reader of {window}.");
        }

        var told = tree.ToSnapshot();
        for (var i = 0; i < Math.Max(told.Nodes.Length, expected.Nodes.Length); i++)
        {
            var (has, wants) = (i < told.Nodes.Length ? told.Nodes[i] : default, i < expected.Nodes.Length ? expected.Nodes[i] : default);
            var place = _inspector.GetVisual(wants.Target) is { } visual ? new RectF64(visual.GetPositionInWindow(), visual.Size) : default;
            if (has with { Bounds = default, IsVisible = false } != wants with { Bounds = default, IsVisible = false } || !IsNear(has.Bounds, place) || (!isMoving && has.IsVisible != wants.IsVisible))
            {
                throw new TestFailedException(
                    $"A screen reader was not told of a change. Describe may read only what notifies its readers, such as a bindable property or a State. "
                    + $"The reader knows {Write(has, has.Bounds)}, and it is {Write(wants, place)}. {TreeText.Compare(expected.ToString(), told.ToString())}");
            }
        }

        var focus = window.FocusedVisual;
        while (focus is not null && !tree.TryGet(focus.Number, out _))
        {
            focus = focus.Parent;
        }

        var state = expected.Windows[0] with { Scene = tree.Window.Scene, Focus = _inspector.GetNode(focus ?? window) };
        if (tree.Window != state)
        {
            throw new TestFailedException($"A screen reader was not told of a change of the window. It knows {tree.Window}, and it is {state}.");
        }

        static string Write(in UINode node, RectF64 place) => node.Number == 0 ? "no node" : FormattableString.Invariant($"{node} in [{node.Parent}] at {place}, {(node.IsVisible ? "visible" : "not visible")}");

        static bool IsNear(RectF64 one, RectF64 other)
            => Math.Abs(one.Left - other.Left) + Math.Abs(one.Top - other.Top) + Math.Abs(one.Right - other.Right) + Math.Abs(one.Bottom - other.Bottom) < Tolerance;
    }

    public void Dispose() => _listening.Dispose();

    private void Apply(SemanticUpdate update)
    {
        UpdateCount++;
        var number = update.Window.Target.Number;
        if (update.IsClosed)
        {
            _trees.Remove(number);
            return;
        }

        if (!_trees.TryGetValue(number, out var tree))
        {
            _trees.Add(number, tree = new SemanticTree());
            if (!update.IsWhole)
            {
                throw new TestFailedException("The first update of a window is not the whole tree.");
            }
        }

        tree.Apply(update);
    }
}
