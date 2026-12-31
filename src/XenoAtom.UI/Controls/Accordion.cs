// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Several <see cref="Collapsible"/> below each other with a line between them, of which one is open.</summary>
/// <remarks>
/// <code>
/// new Plate(new Accordion(
///     new Collapsible("Restart", CreateRestart) { IsExpanded = true },
///     new Collapsible("Environment", CreateEnvironment) { Summary = "empty" }))
/// </code>
/// <para>
/// When somebody opens one, the others close. What the app opens itself stays open until then. Other visuals can be around them, such as a <see cref="ForEach{T, TKey}"/> that
/// makes some.
/// </para>
/// </remarks>
public sealed partial class Accordion : Panel, IOwnItems
{
    private const double Line = 1;

    /// <summary>Initializes a new instance of the <see cref="Accordion"/> class.</summary>
    /// <param name="children">What is in it.</param>
    public Accordion(params ReadOnlySpan<Visual> children) : base(children) => HorizontalAlignment = HorizontalAlignment.Stretch;

    /// <summary>Gets or sets whether several can be open. Then only the lines and the keys are different from a <see cref="VStack"/>.</summary>
    [Bindable]
    public partial bool AllowsSeveral { get; set; }

    /// <summary>Closes all but one.</summary>
    internal void CloseOthers(Collapsible opened)
    {
        if (!Bind.AllowsSeveral.Peek())
        {
            Close(this, opened);
        }
    }

    /// <summary>Gets where a key goes from a title, or <see langword="null"/>.</summary>
    internal Collapsible? Find(Collapsible from, Key key) => key switch
    {
        Key.Down => ItemTree.GetNext(this, from, 1),
        Key.Up => ItemTree.GetNext(this, from, -1),
        Key.Home => ItemTree.GetNext<Collapsible>(this, null, 1),
        Key.End => ItemTree.GetNext<Collapsible>(this, null, -1),
        _ => null,
    };

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Group;

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var padding = context.Round(Padding);
        return StackLayout.Measure(context.Deflate(padding), Children, Line, isVertical: true).Inflate(padding);
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
        => StackLayout.Arrange(context, Children, context.Bounds.Deflate(context.Round(Padding)), Line, isVertical: true);

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        var isFirst = true;
        var part = 0;
        foreach (var child in Children)
        {
            part++;
            if (child.IsCollapsed)
            {
                continue;
            }

            if (!isFirst)
            {
                // From one side to the other, whatever the space around the titles is.
                using (context.Moving(part, new PointF64(0, child.Position.Y - Line), SystemWindow!.Motions.Room.MotionNow))
                {
                    context.Fill(new RectF64(0, 0, context.Bounds.Right, Line), ThemeColor.Line);
                }
            }

            isFirst = false;
            context.Draw(child);
        }
    }

    private static void Close(Visual around, Collapsible opened)
    {
        foreach (var child in around.UntrackedChildren)
        {
            if (child is Collapsible item)
            {
                if (!ReferenceEquals(item, opened))
                {
                    item.Turn(false);
                }
            }
            else if (child is not Accordion)
            {
                Close(child, opened);
            }
        }
    }
}
