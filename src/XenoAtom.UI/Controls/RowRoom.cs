// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The room that the rows of a list have made for what somebody drags.</summary>
/// <param name="Index">The row before which it is, or the number of rows.</param>
/// <param name="Height">How high it is.</param>
/// <param name="Lifted">The rows of the same list that are in it, in their order, or <see langword="null"/>.</param>
internal sealed record RowRoom(int Index, double Height, List<int>? Lifted)
{
    /// <summary>Gets whether no row goes anywhere when this room comes in the place of another one.</summary>
    public bool IsSame(RowRoom other)
        => Index == other.Index && Height == other.Height && (Lifted is { } lifted ? other.Lifted is { } others && lifted.SequenceEqual(others) : other.Lifted is null);
}

/// <summary>The slot in the room. When the room closes, it fades on what has landed there.</summary>
internal sealed partial class RowSlot : Structure
{
    private readonly Face _face = new() { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };

    public RowSlot()
    {
        IsHitTestVisible = false;
        SetTransition(Transition.Fade, default, default);
    }

    [Bindable]
    public partial bool IsOpen { get; set; }

    /// <inheritdoc/>
    internal override (Motion Coming, Motion Leaving)? GetControlTransition(MotionSettings motions) => (Motion.None, motions.Room == Motion.None ? Motion.None : Motion.Eighth);

    /// <inheritdoc/>
    internal override void UpdateContent() => SetContent(IsOpen ? _face : null);

    private sealed class Face : Visual
    {
        /// <inheritdoc/>
        protected override void OnRender(DrawContext context) => Scope!.GetDropLook().DrawSlot(context, context.Bounds);
    }
}
