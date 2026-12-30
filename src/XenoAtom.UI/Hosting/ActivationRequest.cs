// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Hosting;

/// <summary>What the user wants to open with the application, see <see cref="Application.Opened"/>.</summary>
public readonly record struct ActivationRequest
{
    /// <summary>Gets the files and folders. The list is empty when the user has only started the application again.</summary>
    public FileList Files { get => field ?? FileList.Empty; init; }

    /// <summary>Gets the texts of the command line, the paths of <see cref="Files"/> too, or a link that belongs to the application.</summary>
    public ImmutableArray<string> Arguments { get => field.IsDefault ? [] : field; init; }

    /// <summary>Gets the folder in which the command was given, for a path in <see cref="Arguments"/> that is not a full one, or <see langword="null"/>.</summary>
    public string? Folder { get; init; }

    /// <summary>Gets a text of the system with which a window is allowed to come to the front, or <see langword="null"/>.</summary>
    public string? Token { get; init; }
}
