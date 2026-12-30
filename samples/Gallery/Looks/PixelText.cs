// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;

namespace Gallery.Looks;

/// <summary>A few words in letters of 7 rows, as home computers wrote them. The letters are our own, and there are only those that the gallery needs.</summary>
internal sealed class PixelText
{
    public const int Rows = 7;

    /// <summary>Initializes a new instance of the <see cref="PixelText"/> class.</summary>
    /// <param name="text">The text.</param>
    /// <param name="pixel">The side of a pixel. With less than 1, there is a line between two of them.</param>
    public PixelText(string text, double pixel)
    {
        var path = new PathBuilder();
        foreach (var letter in text)
        {
            var rows = GetLetter(letter).Split(' ');
            for (var y = 0; y < Rows; y++)
            {
                for (var x = 0; x < rows[y].Length; x++)
                {
                    if (rows[y][x] == 'X')
                    {
                        path.AddRect(RectF64.FromSize(Columns + x, y, pixel, pixel));
                    }
                }
            }

            Columns += rows[0].Length + 1;
        }

        // There is no space after the last letter.
        Columns--;
        Path = path.Build();
    }

    /// <summary>Gets how many pixels the text is wide.</summary>
    public int Columns { get; }

    /// <summary>Gets the pixels, each of them 1 wide and 1 high.</summary>
    public GeometryPath Path { get; }

    private static string GetLetter(char letter) => letter switch
    {
        'A' => "..XX.. .XXXX. XX..XX XX..XX XXXXXX XX..XX XX..XX",
        'D' => "XXXXX. XX..XX XX..XX XX..XX XX..XX XX..XX XXXXX.",
        'E' => "XXXXXX XX.... XX.... XXXXX. XX.... XX.... XXXXXX",
        'I' => "XXXX .XX. .XX. .XX. .XX. .XX. XXXX",
        'R' => "XXXXX. XX..XX XX..XX XXXXX. XX.XX. XX..XX XX..XX",
        'U' => "XX..XX XX..XX XX..XX XX..XX XX..XX XX..XX .XXXX.",
        'X' => "XX..XX XX..XX .XXXX. ..XX.. .XXXX. XX..XX XX..XX",
        'Y' => "XX..XX XX..XX XX..XX .XXXX. ..XX.. ..XX.. ..XX..",
        'e' => "...... ...... .XXXX. XX..XX XXXXXX XX.... .XXXX.",
        'm' => "........ ........ XXXXXXX. XX.XX.XX XX.XX.XX XX.XX.XX XX.XX.XX",
        'n' => "...... ...... XXXXX. XX..XX XX..XX XX..XX XX..XX",
        'o' => "...... ...... .XXXX. XX..XX XX..XX XX..XX .XXXX.",
        't' => ".XX.. .XX.. XXXXX .XX.. .XX.. .XX.. ..XXX",
        '.' => ".. .. .. .. .. XX XX",
        _ => throw new ArgumentOutOfRangeException(nameof(letter), letter, "Nobody has drawn this letter yet."),
    };
}
