// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Hosting;

/// <summary>The id of an application and the folders in which it may write, as the system gives them. <see cref="Application.Identity"/> has it.</summary>
/// <param name="AppId">The id. When the application names another one in its code, it does not start.</param>
public sealed record AppIdentity(string AppId)
{
    /// <summary>Gets the folder for settings, which the system keeps, or <see langword="null"/>. It can be missing on the disk until something is written.</summary>
    public string? SettingsFolder { get; init; }

    /// <summary>Gets the folder for what can be made again, or <see langword="null"/>. It can be missing on the disk until something is written.</summary>
    public string? CacheFolder { get; init; }
}
