// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Settings.Model;

/// <summary>The path of a setting in its group, such as <c>nameServers</c> or <c>cards/52:54:00:12:34:56/address</c>. A <c>/</c> in a key is written as <c>~1</c>, as in a JSON Pointer.</summary>
public static class SettingPath
{
    /// <summary>Adds a name.</summary>
    /// <param name="path">The path, or an empty text for the group itself.</param>
    /// <param name="name">The name or the key.</param>
    /// <returns>The longer path.</returns>
    public static string Append(string path, string name)
    {
        var part = name.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);
        return path.Length == 0 ? part : $"{path}/{part}";
    }

    /// <summary>Gets the path of what a setting is in.</summary>
    /// <param name="path">The path.</param>
    /// <returns>The path without its last name, or an empty text for a setting of the group itself.</returns>
    public static string GetParent(string path) => path.LastIndexOf('/') is >= 0 and var end ? path[..end] : "";

    /// <summary>Gets the names of a path.</summary>
    /// <param name="path">The path.</param>
    /// <returns>The names.</returns>
    public static string[] Split(string path)
        => path.Length == 0 ? [] : Array.ConvertAll(path.Split('/'), static part => part.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal));
}
