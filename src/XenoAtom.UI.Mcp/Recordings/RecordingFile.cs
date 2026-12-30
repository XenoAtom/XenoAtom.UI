// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Model;

/// <summary>Writes a <see cref="Recording"/> as JSON with gzip, and reads one that anybody can have made: it can be damaged, or made to do harm.</summary>
internal static class RecordingFile
{
    /// <summary>The end of the name of such a file, without the dot.</summary>
    public const string Extension = "xaui-recording";

    public const int MaxDepth = 16;

    /// <summary>The largest number of frames, of changes and of nodes.</summary>
    public const int MaxEntries = 100_000;

    /// <summary>The longest text in UTF-16.</summary>
    public const int MaxTextLength = 8192;

    /// <summary>How deep the tree can be. Whoever shows it goes into it by calls.</summary>
    public const int MaxTreeDepth = 500;

    private const int MaxPackedBytes = 32 * 1024 * 1024;
    private const int MaxBytes = 256 * 1024 * 1024;

    // All objects in the file and all that is in a list: frames with their scenes and two times, changes, messages, nodes with their boxes, and windows.
    private const int MaxObjects = 800_000;
    private const int MaxWindows = 1000;

    // More than 30 years in microseconds. Sums of some of them still fit.
    private const long MaxNumber = 1L << 50;

    /// <summary>Writes a recording.</summary>
    /// <returns>The whole file.</returns>
    /// <exception cref="InvalidDataException">It is so large that nobody could read it.</exception>
    public static byte[] Write(Recording recording)
    {
        Check(recording);
        var json = JsonSerializer.SerializeToUtf8Bytes(recording, RecordingJson.Default.Recording);
        using var file = new MemoryStream();
        if (json.Length <= MaxBytes)
        {
            using var packed = new GZipStream(file, CompressionLevel.Optimal, leaveOpen: true);
            packed.Write(json);
        }

        return file.Length is > 0 and <= MaxPackedBytes ? file.ToArray() : throw new InvalidDataException("The recording is too large.");
    }

    /// <summary>Reads a recording. It takes a while, so call it outside of the UI thread.</summary>
    /// <exception cref="InvalidDataException">It is no recording, or a wrong one. The message says it to a person.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public static Recording Read(Stream file)
    {
        try
        {
            var json = Unpack(file);
            CheckText(json);
            var recording = JsonSerializer.Deserialize(json, RecordingJson.Default.Recording) ?? throw CreateDamaged();
            Check(recording);
            return recording;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // A text with half a character is the second one.
            throw new InvalidDataException("The recording is damaged.", exception);
        }
    }

    private static InvalidDataException CreateDamaged() => new("The recording is damaged.");

    private static InvalidDataException CreateTooLarge() => new("The recording is larger than the inspector reads.");

    /// <summary>Unpacks at most <see cref="MaxBytes"/>. A small file can become a very large one.</summary>
    private static ReadOnlySpan<byte> Unpack(Stream file)
    {
        using var packed = new MemoryStream();
        Copy(file, packed, MaxPackedBytes);
        packed.Position = 0;
        if (packed.Length < 2 || packed.ReadByte() != 0x1F || packed.ReadByte() != 0x8B)
        {
            throw new InvalidDataException("This is no recording of the inspector.");
        }

        packed.Position = 0;
        var json = new MemoryStream();
        try
        {
            using var unpacked = new GZipStream(packed, CompressionMode.Decompress);
            Copy(unpacked, json, MaxBytes);
        }
        catch (InvalidDataException exception) when (exception.Data[nameof(MaxBytes)] is null)
        {
            throw new InvalidDataException("The recording is damaged.", exception);
        }

        return json.GetBuffer().AsSpan(0, (int)json.Length);

        static void Copy(Stream from, MemoryStream to, int max)
        {
            var buffer = new byte[81920];
            while (from.Read(buffer) is > 0 and var count)
            {
                if (to.Length + count > max)
                {
                    var exception = CreateTooLarge();
                    exception.Data[nameof(MaxBytes)] = max;
                    throw exception;
                }

                to.Write(buffer, 0, count);
            }
        }
    }

    /// <summary>Looks at the text before anything is made of it: a few bytes can stand for an object that needs a hundred.</summary>
    private static void CheckText(ReadOnlySpan<byte> json)
    {
        var reader = new Utf8JsonReader(json, new JsonReaderOptions { MaxDepth = MaxDepth });

        // The first two members say what the file is, also when a newer inspector has written the rest in another way.
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject
            || !reader.Read() || reader.TokenType != JsonTokenType.PropertyName || !reader.ValueTextEquals("format")
            || !reader.Read() || reader.TokenType != JsonTokenType.String || !reader.ValueTextEquals(Recording.FormatName)
            || !reader.Read() || reader.TokenType != JsonTokenType.PropertyName || !reader.ValueTextEquals("version")
            || !reader.Read() || reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out var version) || version < 1)
        {
            throw new InvalidDataException("This is no recording of the inspector.");
        }

        if (version > Recording.NewestVersion)
        {
            throw new InvalidDataException("A newer inspector has made this recording. Update this one to open it.");
        }

        var (objects, values, isMember) = (0, 0, false);
        while (reader.Read())
        {
            // A list can have a million times nothing, and needs room for each.
            objects += !isMember && reader.TokenType is not (JsonTokenType.PropertyName or JsonTokenType.EndObject or JsonTokenType.EndArray) ? 1 : 0;
            isMember = reader.TokenType == JsonTokenType.PropertyName;
            switch (reader.TokenType)
            {
                case JsonTokenType.String:
                    // No character has more bytes than the six of an escape such as \u0041.
                    if (reader.ValueSpan.Length > MaxTextLength * 6 || (reader.ValueSpan.Length > MaxTextLength && reader.GetString()!.Length > MaxTextLength))
                    {
                        throw CreateTooLarge();
                    }

                    break;
            }

            values++;
            if (objects > MaxObjects || values > MaxObjects * 50)
            {
                throw CreateTooLarge();
            }
        }
    }

    /// <summary>Checks what the window relies on. A list can have a hole in it, whatever its type says.</summary>
    private static void Check(Recording recording)
    {
        // A member that is missing is null, and only a list says so.
        Require(recording is { Windows: not null, Frames: not null, Changes: not null, Messages: not null, Nodes: not null });
        CheckString(recording.App);
        Limit(recording.Windows.Count, MaxWindows);
        var windows = new HashSet<string>();
        foreach (var window in recording.Windows)
        {
            Require(window is not null && IsNumber(window.Window) && windows.Add(window.Window) && (window.Focus is null || IsNumber(window.Focus)));
            Require(IsSize(window!.Width) && IsSize(window.Height) && window.Scale is > 0 and <= 100);
            CheckNumbers(window.Scene);
        }

        windows.Clear();
        Limit(recording.Frames.Count, MaxWindows);
        var (scenes, frames, times) = (0L, 0L, 0L);
        foreach (var list in recording.Frames)
        {
            Require(list is { Scenes: not null, Frames: not null, GpuTimes: not null, ShownTimes: not null } && IsNumber(list.Window) && windows.Add(list.Window));
            Limit(scenes += list!.Scenes.Count, MaxEntries);
            Limit(frames += list.Frames.Count, MaxEntries);
            Limit(times += list.GpuTimes.Count, MaxEntries * 2);
            Limit(times += list.ShownTimes.Count, MaxEntries * 2);
            var last = 0L;
            foreach (var scene in list.Scenes)
            {
                Require(scene is not null && scene.Scene > last && (scene.SlowestGroup is null || IsNumber(scene.SlowestGroup)));
                last = scene!.Scene;
                CheckNumbers(scene.Scene, scene.End, scene.Update, scene.Measure, scene.Arrange, scene.Record, scene.Rounds, scene.Measured, scene.Arranged, scene.Recorded,
                    scene.Groups, scene.Allocated, scene.SlowestTime, scene.InputTime, scene.HandlerStart, scene.Handlers);
                CheckText(scene.Input);
            }

            var keys = new HashSet<long>();
            foreach (var frame in list.Frames)
            {
                // The number of a frame of a popup is very large on purpose, and nobody counts with it.
                Require(frame is not null && keys.Add(frame.Frame));
                CheckNumbers(frame!.Scene, frame.End, frame.Draw, frame.Present, frame.Interval, frame.Allocated, frame.DrawnPixels, frame.WindowPixels, frame.DrawCalls);
            }

            foreach (var time in list.GpuTimes.Concat(list.ShownTimes))
            {
                Require(time is not null);
                CheckNumbers(time!.Time);
            }
        }

        Limit(recording.Changes.Count, MaxEntries);
        var number = 0L;
        foreach (var change in recording.Changes)
        {
            // Each cause comes before what it has caused, so nothing is its own cause.
            Require(change is not null && change.Number > number && change.Cause < change.Number);
            number = change!.Number;
            CheckNumbers(change.Number, change.Cause, change.Window, change.Visuals, change.Scene, change.Time);
            Require((change.Target is null || IsNumber(change.Target)) && (change.WriterTarget is null || IsNumber(change.WriterTarget)));
            CheckString(change.Kind);
            CheckString(change.Subject);
            CheckText(change.Id, change.Name, change.OldValue, change.NewValue, change.Run, change.Writer);
        }

        Limit(recording.Messages.Count, MaxEntries);
        foreach (var message in recording.Messages)
        {
            CheckString(message);
        }

        Limit(recording.Nodes.Count, MaxEntries);
        Limit(recording.Nodes.Count(static node => node is { Parent: 0 }), MaxWindows);
        var depths = new Dictionary<int, int> { [0] = 0 };
        foreach (var node in recording.Nodes)
        {
            Require(node is not null && node.Number > 0 && depths.TryGetValue(node.Parent, out var depth) && depth < MaxTreeDepth && depths.TryAdd(node.Number, depth + 1));
            Require(node!.Bounds is { } box && IsPlace(box.X) && IsPlace(box.Y) && IsPlace(box.Width) && IsPlace(box.Height));
            CheckString(node.Type);
            CheckString(node.Role);
            CheckText(node.Id);
        }

        static void Require([DoesNotReturnIf(false)] bool condition)
        {
            if (!condition)
            {
                throw CreateDamaged();
            }
        }

        static void Limit(long count, long max)
        {
            if (count > max)
            {
                throw CreateTooLarge();
            }
        }

        static void CheckNumbers(params ReadOnlySpan<long> numbers)
        {
            foreach (var number in numbers)
            {
                Require(number is >= 0 and <= MaxNumber);
            }
        }

        static void CheckText(params ReadOnlySpan<string?> texts)
        {
            foreach (var text in texts)
            {
                Limit(text?.Length ?? 0, MaxTextLength);
            }
        }

        static void CheckString(string? text)
        {
            Require(text is not null);
            Limit(text!.Length, MaxTextLength);
        }

        static bool IsNumber(string? node) => NodeRef.TryParse(node, out _);
        static bool IsSize(double size) => size is >= 0 and <= 1e6;
        static bool IsPlace(double place) => Math.Abs(place) <= 1e9;
    }
}
