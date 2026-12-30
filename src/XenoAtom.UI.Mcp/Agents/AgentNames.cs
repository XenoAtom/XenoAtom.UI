// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;

namespace XenoAtom.UI.Mcp.Agents;

/// <summary>Makes the name and the color by which people tell agents apart. A name comes from outside.</summary>
internal static class AgentNames
{
    /// <summary>The largest number of characters of a name.</summary>
    public const int MaxLength = 40;

    /// <summary>What an agent is called that has not said its name.</summary>
    public const string Unknown = "Agent";

    private static readonly string[] s_colorNames = ["violet", "yellow", "magenta", "mint", "brown", "green", "pink", "olive"];

    // Each two differ for people who see less red, green or blue, and all from the azure of the focus: at least 9.7 in OKLab x 100, simulated with the matrices of Machado.
    private static readonly Color[] s_colors =
    [
        Color.FromSrgb(0x64, 0x2D, 0xA4), Color.FromSrgb(0xFC, 0xDD, 0x5B), Color.FromSrgb(0xB1, 0x49, 0x84), Color.FromSrgb(0x62, 0xFE, 0xCB),
        Color.FromSrgb(0x85, 0x39, 0x00), Color.FromSrgb(0x8E, 0xBB, 0x69), Color.FromSrgb(0xE2, 0x8B, 0xB8), Color.FromSrgb(0x6C, 0x7E, 0x1E),
    ];

    /// <summary>Gets how many colors there are.</summary>
    public static int ColorCount => s_colors.Length;

    /// <summary>Gets a color by its number, which begins again after the last one.</summary>
    public static Color GetColor(int index) => s_colors[index % s_colors.Length];

    /// <summary>Gets the word for a color.</summary>
    public static string GetColorName(int index) => s_colorNames[index % s_colorNames.Length];

    /// <summary>Gets the number of a color by its word. One that a newer app has and this program does not know is the first one.</summary>
    public static int FindColor(string name) => Math.Max(0, Array.IndexOf(s_colorNames, name));

    /// <summary>Gets the color of a text on one of the colors.</summary>
    public static Color GetInk(int index) => HasLightInk(index) ? Color.FromSrgb(255, 255, 255) : Color.FromSrgb(0x14, 0x1C, 0x2A);

    /// <summary>Gets whether a color is so dark that its text is light.</summary>
    public static bool HasLightInk(int index) => (index % s_colors.Length) is 0 or 2 or 4 or 7;

    /// <summary>Makes a name that has one line, no control characters and no marks that turn the direction of a text, and that is not too long.</summary>
    public static string Clean(string? name)
    {
        var text = new StringBuilder();
        var hasSpace = false;
        foreach (var rune in (name ?? "").EnumerateRunes())
        {
            // Marks of the direction and characters without a width are in the category Format.
            var category = Rune.GetUnicodeCategory(rune);
            if (Rune.IsWhiteSpace(rune) || category is UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)
            {
                hasSpace = text.Length > 0;
                continue;
            }

            if (category is UnicodeCategory.Format or UnicodeCategory.Surrogate or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned || rune == Rune.ReplacementChar)
            {
                continue;
            }

            var length = rune.Utf16SequenceLength + (hasSpace ? 1 : 0);
            if (text.Length + length > MaxLength)
            {
                break;
            }

            if (hasSpace)
            {
                text.Append(' ');
                hasSpace = false;
            }

            text.Append(rune);
        }

        return text.Length == 0 ? Unknown : text.ToString();
    }

    /// <summary>Gets the part of a name that stands beside the pointer: <c>Claude</c> of <c>Claude: tests of the dialog</c>. The rest is for those who ask.</summary>
    public static string GetShort(string name) => name.IndexOf(':') is > 0 and var end ? name[..end].TrimEnd() : name;

    /// <summary>Adds a number when somebody has the name already.</summary>
    public static string MakeUnique(string name, IReadOnlyCollection<string> others)
    {
        var unique = name;
        for (var number = 2; others.Contains(unique, StringComparer.OrdinalIgnoreCase); number++)
        {
            unique = string.Create(CultureInfo.InvariantCulture, $"{name} {number}");
        }

        return unique;
    }
}
