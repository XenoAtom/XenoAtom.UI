// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Hosting;

/// <summary>What an application that already runs should do.</summary>
public readonly record struct ActivationRequest
{
    /// <summary>Gets the arguments of the command line, the files or the links to open.</summary>
    public ImmutableArray<string> Arguments { get => field.IsDefault ? [] : field; init; }

    /// <summary>Gets a text of the system with which a window is allowed to come to the front, or <see langword="null"/>.</summary>
    public string? Token { get; init; }
}
