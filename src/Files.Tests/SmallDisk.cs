// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Sources;
using XenoAtom.Drawing;

namespace Files.Tests;

/// <summary>A small disk with a few files of each kind, whose names and dates the tests know.</summary>
internal static class SmallDisk
{
    private static readonly DateTime s_start = new(2026, 3, 2, 8, 0, 0, DateTimeKind.Utc);

    public static PracticeFiles Create(TimeProvider time)
    {
        var disk = new PracticeFiles(time);
        Fill(disk);
        return disk;
    }

    private static void Fill(PracticeFiles disk)
    {
        disk.Write("Read me.txt", """
            This disk is only played. It is in memory, and all that you do with it is gone when the app ends.

            Try to copy, to move and to delete, and take it back with Ctrl+Z.
            """);
        disk.Write("Letters/Garden.txt", "Dear Ada,\n\nthe tomatoes are red at last. Come on Sunday, and bring a basket.\n\nYours, Grace\n");
        disk.Write("Letters/To the school.txt", "Good morning,\n\nMika has a cold and stays at home today.\n\nKind regards\n");
        disk.AddFile("Letters/Contract.pdf", 184_320);
        for (var i = 1; i <= 12; i++)
        {
            disk.AddFile($"Sound/Track {i}.flac", 21_000_000 + (i * 1_234_567));
        }

        disk.AddFile("Sound/Cover.txt", 0);
        disk.Write("Code/readme.md", "# Kettle\n\nA small program that says when the water boils.\n");
        disk.Write("Code/kettle.cs", "while (sensor.Temperature < 100)\n{\n    await Task.Delay(500);\n}\n\nbell.Ring();\n");
        disk.Write("Code/data/limits.json", "{\n  \"least\": 20,\n  \"most\": 100\n}\n");
        disk.Write("Code/.settings", "width = 1200\n");
        disk.AddFile("Code/kettle.zip", 48_128);
        disk.AddLink("Newest letter", "Letters/Garden.txt");
        disk.AddLink("Songs", "Sound");
        disk.AddFolder("Empty");
        string[] pictures = ["Sunrise", "Lake", "Forest", "Evening"];
        for (var i = 0; i < pictures.Length; i++)
        {
            disk.Write($"Pictures/{pictures[i]}.png", Draw(i));
        }

        disk.AddFile("Films/Holiday.mp4", 1_834_000_000);
        disk.AddFile("Films/Old/Wedding.mp4", 734_000_000);
        disk.AddFile("Old backup.zip", 6_442_450_944);

        // Dates that are always the same, so that pictures of the app are too.
        var day = 0;
        foreach (var path in (string[])["Read me.txt", "Letters/Garden.txt", "Letters/To the school.txt", "Letters/Contract.pdf", "Letters", "Code/readme.md", "Code/kettle.cs", "Code/data/limits.json", "Code/data", "Code/.settings", "Code/kettle.zip", "Code", "Newest letter", "Songs", "Empty", "Films/Holiday.mp4", "Films/Old/Wedding.mp4", "Films/Old", "Films", "Old backup.zip", "Sound/Cover.txt", .. Enumerable.Range(1, 12).Select(static i => $"Sound/Track {i}.flac"), "Sound", .. pictures.Select(static name => $"Pictures/{name}.png"), "Pictures"])
        {
            day++;
            disk.SetNode(path, modified: s_start.AddDays(day * 3).AddMinutes(day * 47));
        }
    }

    /// <summary>Draws a sky, a sun and a hill.</summary>
    private static byte[] Draw(int number)
    {
        const int Width = 320;
        const int Height = 200;
        (Color Sky, Color Sun, Color Hill)[] colors = [(Get(0xF4B183), Get(0xFFE9A8), Get(0x5B4B6E)), (Get(0x9CC9E8), Get(0xFFFFFF), Get(0x2F6C8F)), (Get(0xCFE8CF), Get(0xFFF6C2), Get(0x2F5D3A)), (Get(0x2C3559), Get(0xF0E3C0), Get(0x141A30))];
        var (sky, sun, hill) = colors[number];
        var recorder = new PictureRecorder();
        recorder.FillRect(new RectF64(0, 0, Width, Height), sky);
        recorder.FillEllipse(new RectF64(60 + (number * 50), 30, 104 + (number * 50), 74), sun);
        recorder.FillEllipse(new RectF64(-60, 120, 220, 320), hill);
        recorder.FillEllipse(new RectF64(120, 140, 420, 340), hill);
        return recorder.ToBitmap(new Size32(Width, Height)).Encode(new PngEncodeOptions());
    }

    private static Color Get(int rgb) => Color.FromSrgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
