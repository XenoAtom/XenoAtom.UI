// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The room that the rows of a list have made for what somebody drags.</summary>
/// <param name="Index">The row before which it is, or the number of rows.</param>
/// <param name="Height">How high it is. Between tiles it is as high as one of them.</param>
/// <param name="Lifted">The rows of the same list that are in it, in their order, or <see langword="null"/>.</param>
internal readonly record struct RowRoom(int Index, double Height, List<int>? Lifted)
{
    /// <summary>Gets in which place the first tile lands.</summary>
    public int FirstPlace => Index - CountLifted(Index);

    /// <summary>Gets how many places of tiles are in the room. For what comes from somewhere else it is one, so that the tiles do not go far.</summary>
    public int Places => Lifted?.Count ?? 1;

    /// <summary>Gets in which place a tile is while the room is open.</summary>
    public int GetPlace(int index)
    {
        var before = CountLifted(index);
        if (Lifted is not null && before < Lifted.Count && Lifted[before] == index)
        {
            return FirstPlace + before;
        }

        return index - before + (index >= Index ? Places : 0);
    }

    private int CountLifted(int index) => Lifted?.BinarySearch(index) is { } found ? found < 0 ? ~found : found : 0;

    /// <summary>Gets whether no row goes anywhere when this room comes in the place of another one.</summary>
    public bool IsSame(in RowRoom other)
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
