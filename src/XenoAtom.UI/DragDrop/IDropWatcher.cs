// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.DragDrop;

/// <summary>A target that shows by itself what a drag does, so that the drag draws no marks on it.</summary>
internal interface IDropWatcher
{
    /// <summary>A drag has begun, or is somewhere else now, or has ended.</summary>
    /// <param name="stage">What there is to show.</param>
    /// <param name="data">What is dragged, or <see langword="null"/> when nobody knows yet.</param>
    /// <param name="reason">Why it is refused, or <see langword="null"/>.</param>
    void OnDrag(DropStage stage, DragData? data, string? reason);

    /// <summary>What somebody has let go here, or has pasted, was refused, and they have not seen why before.</summary>
    /// <param name="reason">Why.</param>
    void OnRefused(string reason);

    /// <summary>Finds the words that somebody reads during the drag, in the window. The picture in the hand stays off them.</summary>
    RectF64 FindWords();

    /// <summary>It gets what is dragged now.</summary>
    /// <returns>What finds the place in the window to which the picture flies. It is called after the next layout, when what was dropped is there.</returns>
    Func<RectF64?> WatchLanding();
}

/// <summary>What a drag is for one target.</summary>
internal enum DropStage
{
    None,
    Offered,
    Over,
    Refused,
}
