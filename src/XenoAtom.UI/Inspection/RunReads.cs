// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Inspection;

/// <summary>What a run of a visual has read. When one of these values changes, the run runs again.</summary>
/// <param name="Run">The run.</param>
/// <param name="Target">The visual to which the run belongs. For <see cref="RunKind.Record"/> it is the root of the group that is recorded together.</param>
/// <param name="Reads">
/// The values. Left out are the theme and the styles, and the properties of visuals that notify the runs themselves, such as <see cref="Visual.Width"/>,
/// <see cref="Visual.IsVisible"/> and <see cref="Controls.TextBlock.Text"/>. When one of them follows a value of the app, this value is here.
/// </param>
public readonly record struct RunReads(RunKind Run, NodeRef Target, ImmutableArray<ValueSource> Reads);
