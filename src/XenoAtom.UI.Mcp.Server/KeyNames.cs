// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Mcp.Server;

/// <summary>Reads keys as people write them, such as <c>Ctrl+C</c>. The app gets the key and its modifiers apart, with the names of the framework.</summary>
internal static class KeyNames
{
    /// <summary>Reads a key.</summary>
    /// <param name="key">The key, perhaps with modifiers before it and a plus between them.</param>
    /// <param name="modifiers">More modifiers, with a comma or a plus between them.</param>
    /// <returns>Both in the names of the framework. What has another name stays as it is, and the app refuses it.</returns>
    public static (string? Key, string? Modifiers) Read(string? key, string? modifiers)
    {
        var held = modifiers is null ? [] : modifiers.Split([',', '+'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(GetModifier).ToList();
        if (key is not null)
        {
            var parts = key.Split('+', StringSplitOptions.TrimEntries);
            if (parts.Length > 1 && !parts.Contains(""))
            {
                held.AddRange(parts[..^1].Select(GetModifier));
                key = parts[^1];
            }

            key = GetKey(key);
        }

        return (key, held.Count == 0 ? null : string.Join(", ", held.Distinct(StringComparer.OrdinalIgnoreCase)));
    }

    private static string GetModifier(string name) => name.ToUpperInvariant() switch
    {
        "CTRL" => "Control",
        "CMD" or "COMMAND" or "WIN" or "META" or "SUPER" => "System",
        "OPTION" => "Alt",
        _ => name,
    };

    private static string GetKey(string name) => name.Trim().ToUpperInvariant() switch
    {
        [>= '0' and <= '9' and var digit] => $"D{digit}",
        "ESC" => "Escape",
        "RETURN" => "Enter",
        "DEL" => "Delete",
        "ARROWLEFT" => "Left",
        "ARROWRIGHT" => "Right",
        "ARROWUP" => "Up",
        "ARROWDOWN" => "Down",

        // A key that is held down can be a modifier itself.
        _ => GetModifier(name.Trim()),
    };
}
