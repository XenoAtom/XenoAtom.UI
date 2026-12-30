// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Mcp;

/// <summary>
/// Reads the names of an enum that somebody else has written. A number is no name, although <see cref="Enum"/> takes it: it can be a value that nobody expects.
/// </summary>
internal static class EnumNames
{
    /// <summary>Reads one name. Case does not count.</summary>
    /// <returns>Whether there is such a name.</returns>
    public static bool TryParse<T>(string? name, out T value) where T : struct, Enum
    {
        value = default;
        return name is not null && Enum.GetNames<T>().Contains(name.Trim(), StringComparer.OrdinalIgnoreCase) && Enum.TryParse(name, ignoreCase: true, out value);
    }

    /// <summary>Reads names with a comma between them. Case does not count.</summary>
    /// <param name="names">The names.</param>
    /// <param name="value">All that are known.</param>
    /// <returns>Whether all are known. An application or a tool with a newer version can have one that is not known here.</returns>
    public static bool TryParseFlags<T>(string? names, out T value) where T : struct, Enum
    {
        value = default;
        if (names is null)
        {
            return false;
        }

        var all = names.Split(',', StringSplitOptions.TrimEntries);
        var known = all.Where(static name => TryParse<T>(name, out _)).ToArray();
        return known.Length > 0 && Enum.TryParse(string.Join(',', known), ignoreCase: true, out value) && known.Length == all.Length;
    }
}
