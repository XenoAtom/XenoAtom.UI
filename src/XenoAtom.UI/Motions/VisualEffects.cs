// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>What only few visuals have: how they move, and how visible they are. Only those have this object.</summary>
internal sealed partial class VisualEffects
{
    /// <summary>How much is seen of a visual that somebody drags.</summary>
    public const double LiftedOpacity = .4;

    [Bindable]
    public partial Motion Animation { get; set; }

    [Bindable]
    public partial double Opacity { get; set; } = 1;

    /// <summary>Whether somebody drags the visual. It stays at its place as a shadow of itself, whatever <see cref="Opacity"/> the app has given it.</summary>
    [Bindable]
    public partial bool IsLifted { get; set; }

    /// <summary>How what is in the visual comes and goes, or the visual itself when it is a layer.</summary>
    [Bindable]
    public partial Transition Transition { get; set; }

    [Bindable]
    public partial Motion Coming { get; set; }

    [Bindable]
    public partial Motion Leaving { get; set; }

    /// <summary>What is around the visual, and how large it is seen.</summary>
    [Bindable]
    public partial VisualFrame? Frame { get; set; }

    /// <summary>From where the visual flies to its place with the next scene, or <see langword="null"/>. Whoever sets it changes the layout too, so nobody has to hear of it.</summary>
    public VisualFlight? Flight { get; set; }
}

/// <summary>Where a visual was seen that goes to another place in the window, or to another window.</summary>
/// <param name="From">The place in the window, with what has made it small.</param>
/// <param name="Zoom">How large it was seen.</param>
/// <param name="Motion">How long it takes.</param>
internal sealed record VisualFlight(RectF64 From, double Zoom, Motion Motion);

/// <summary>How a docking area shows a visual: on a surface that grows and shrinks with it, or as a small picture of itself.</summary>
internal sealed record VisualFrame
{
    /// <summary>Gets the surface behind it, or <see langword="null"/>. With one it is cut off at its edges while it moves.</summary>
    public SceneFrame? Surface { get; init; }

    /// <summary>Gets whether the content is cut off at the edges of the <see cref="Surface"/> also while nothing moves.</summary>
    public bool IsCut { get; init; }

    /// <summary>Gets how large it is seen: below 1 as a small picture of itself. Its corner stays where it is.</summary>
    public double Zoom { get; init; } = 1;
}
