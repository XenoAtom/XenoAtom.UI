// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers.Binary;

namespace Files.Sources;

/// <summary>The sounds of the played disk: small melodies as WAV files, whose samples are calculated while somebody reads them.</summary>
internal static class SampleSounds
{
    private const int Rate = 22050;
    private const int HeaderSize = 44;

    // The steps of a scale in which no two notes sound wrong together.
    private static readonly double[] s_scale = [0, 3, 5, 7, 10, 12, 15];

    /// <summary>Gets the number of bytes of a sound.</summary>
    public static long GetSize(int seconds) => HeaderSize + (2L * Rate * seconds);

    /// <summary>Gets what makes the bytes of a sound.</summary>
    /// <param name="seed">Another one for each melody.</param>
    /// <param name="seconds">How long it is.</param>
    public static SampleContent Create(int seed, int seconds) => (position, part) =>
    {
        if (position < HeaderSize)
        {
            Span<byte> header = stackalloc byte[HeaderSize];
            WriteHeader(header, 2 * Rate * seconds);
            header[(int)position..Math.Min(HeaderSize, (int)Math.Min(int.MaxValue, position + part.Length))].CopyTo(part);
        }

        for (var i = (int)Math.Max(0, HeaderSize - position); i < part.Length; i++)
        {
            var at = position + i - HeaderSize;
            var sample = GetSample(at / 2, seed, seconds);
            part[i] = (byte)(at % 2 == 0 ? sample : sample >> 8);
        }
    };

    private static short GetSample(long index, int seed, int seconds)
    {
        var time = index / (double)Rate;

        // Four notes in a second, each one struck and fading, above a low one that changes every four seconds.
        var (note, bar) = ((int)(time * 4), (int)(time / 4));
        var fade = Math.Exp(-5 * ((time * 4) - note));
        var high = GetTone(Pick(seed, note), 220) * fade;
        var low = GetTone(Pick(seed + 77, bar), 55) * (.4 + (.3 * Math.Exp(-3 * ((time / 4) - bar))));

        // The parts of the song are loud and quiet, and it begins and ends softly.
        var part = .35 + (.65 * (Pick(seed + 5, (int)(time / 11)) / (double)(s_scale.Length - 1)));
        var ends = Math.Min(1, Math.Min(time / 3, Math.Max(0, seconds - time) / 5));
        return (short)(short.MaxValue * .8 * ends * part * ((.62 * high) + (.38 * low)));

        double GetTone(int step, double lowest) => Math.Sin(2 * Math.PI * time * lowest * Math.Pow(2, s_scale[step] / 12));
    }

    private static int Pick(int seed, int index)
    {
        // The same number for the same place in each run, on each computer.
        var hash = ((uint)index * 2654435761u) ^ ((uint)seed * 40503u);
        hash ^= hash >> 15;
        hash *= 2246822519u;
        return (int)((hash ^ (hash >> 13)) % (uint)s_scale.Length);
    }

    private static void WriteHeader(Span<byte> header, int length)
    {
        "RIFF"u8.CopyTo(header);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], length + HeaderSize - 8);
        "WAVEfmt "u8.CopyTo(header[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(header[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(header[20..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(header[22..], 1);
        BinaryPrimitives.WriteInt32LittleEndian(header[24..], Rate);
        BinaryPrimitives.WriteInt32LittleEndian(header[28..], 2 * Rate);
        BinaryPrimitives.WriteInt16LittleEndian(header[32..], 2);
        BinaryPrimitives.WriteInt16LittleEndian(header[34..], 16);
        "data"u8.CopyTo(header[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(header[40..], length);
    }
}
