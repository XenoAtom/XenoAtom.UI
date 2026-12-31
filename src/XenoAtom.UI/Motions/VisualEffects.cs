// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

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
}
