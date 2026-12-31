// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Testing;

/// <summary>Which themes, densities, skins and states a <see cref="StateSheet"/> shows.</summary>
public sealed record StateSheetOptions
{
    /// <summary>Gets the themes, one below the other. By default the three of Timbre.</summary>
    public ImmutableArray<Theme> Themes { get => field.IsDefault ? [Theme.Nocturne, Theme.Aubade, Theme.Marcato] : field; init; }

    /// <summary>Gets the densities of each theme. By default all.</summary>
    public ImmutableArray<Density> Densities { get => field.IsDefault ? [Density.Compact, Density.Regular, Density.Touch] : field; init; }

    /// <summary>Gets the skins, one below the other, each with all themes. By default only the one of Timbre.</summary>
    public ImmutableArray<Skin> Skins { get => field.IsDefault ? [Skin.Default] : field; init; }

    /// <summary>Gets the states, one beside the other. By default those of <see cref="ControlState"/> that the control can have.</summary>
    public ImmutableArray<ControlState> States { get; init; }

    /// <summary>Gets the pixels in one unit. By default 2, to see the details.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a positive number.</exception>
    public double Scale
    {
        get;
        init
        {
            TestOptions.VerifyScale(value, nameof(value));
            field = value;
        }
    } = 2;
}
