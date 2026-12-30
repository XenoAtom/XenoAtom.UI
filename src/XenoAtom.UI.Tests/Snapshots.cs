// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using VerifyTests;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>
/// Compares an app with the files in the folder <c>Verified</c>: the tree as text and the picture as PNG. A test that differs leaves a file with
/// <c>.received</c> beside the one with <c>.verified</c>, and for a picture one with <c>.received.marked</c> that shows where. Who agrees with the new one
/// renames it.
/// </summary>
/// <remarks>
/// It takes the name of the file and of the method in which it is called, so it needs nothing of a test framework. It never waits in the context of an
/// app: Verify is asynchronous, and nobody would run the rest.
/// </remarks>
internal static class Snapshots
{
    [ModuleInitializer]
    public static void Initialize()
    {
        DiffEngine.DiffRunner.Disabled = true;
        VerifierSettings.RegisterStreamComparer("png", Compare);

        // What looks like a folder, a date or a GUID in a tree is a text that the app shows.
        VerifierSettings.DontScrubProjectDirectory();
        VerifierSettings.DontScrubSolutionDirectory();
        VerifierSettings.DontScrubUserProfile();
        VerifierSettings.DontScrubDateTimes();
        VerifierSettings.DontScrubGuids();
    }

    /// <summary>Compares the tree and the picture of the only window, both of the same frame.</summary>
    public static void Verify(this TestApplication app, string? name = null, [CallerFilePath] string file = "", [CallerMemberName] string method = "")
        => Verify(GetPath(file, method, name), app.GetTree(), app.Capture());

    /// <summary>Compares the tree and the picture of one of several windows.</summary>
    public static void Verify(this TestWindow window, string? name = null, [CallerFilePath] string file = "", [CallerMemberName] string method = "")
        => Verify(GetPath(file, method, name), window.GetTree(), window.Capture());

    /// <summary>Compares the tree and the picture of a control.</summary>
    public static void Verify(this TestNode node, string? name = null, [CallerFilePath] string file = "", [CallerMemberName] string method = "")
        => Verify(GetPath(file, method, name), node.GetTree(), node.Capture());

    /// <summary>Compares the picture of a region.</summary>
    public static void Verify(this TestApplication app, string name, RectF64 region, [CallerFilePath] string file = "", [CallerMemberName] string method = "")
        => Verify(GetPath(file, method, name), tree: null, app.Capture(region));

    /// <summary>Compares a picture, such as one with masks.</summary>
    public static void Verify(this Bitmap picture, string? name = null, [CallerFilePath] string file = "", [CallerMemberName] string method = "")
        => Verify(GetPath(file, method, name), tree: null, picture);

    /// <summary>Compares with the files whose names start with a path.</summary>
    /// <param name="path">The folder, and the start of the names.</param>
    /// <param name="tree">The text, or <see langword="null"/> for only a picture.</param>
    /// <param name="picture">The picture.</param>
    /// <param name="isAgain">Whether a test compares with the same files several times. Otherwise it is an error: two places would share them.</param>
    internal static void Verify(string path, string? tree, Bitmap picture, bool isAgain = false)
    {
        var settings = new VerifySettings();
        if (isAgain)
        {
            settings.DisableRequireUniquePrefix();
        }

        // They can be from an earlier run that has failed.
        foreach (var file in new[] { $"{path}.received.txt", $"{path}.received.png", GetMarkedPath(path) })
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }

        using var stream = new MemoryStream();
        picture.Save(stream, PngEncodeOptions.Default);
        stream.Position = 0;
        var targets = new List<Target> { new("png", stream) };
        if (tree is not null)
        {
            targets.Insert(0, new Target("txt", tree));
        }

        var context = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            using var verifier = new InnerVerifier(Path.GetDirectoryName(path)!, Path.GetFileName(path), settings);
            verifier.Verify(targets).GetAwaiter().GetResult();
        }
        catch (Exception)
        {
            try
            {
                MarkDifferences(path);
            }
            catch (Exception exception)
            {
                // Such as a file that is no picture. What differs is more important.
                Console.WriteLine($"There is no marked picture: {exception.Message}");
            }

            throw;
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(context);
        }
    }

    private static string GetPath(string file, string method, string? name)
        => Path.Combine(Path.GetDirectoryName(file)!, "Verified", $"{Path.GetFileNameWithoutExtension(file)}.{method}{(name is null ? "" : $".{name}")}");

    /// <summary>Verify calls this for equal files too, so the bytes come first.</summary>
    private static async Task<CompareResult> Compare(Stream received, Stream verified, IReadOnlyDictionary<string, object> context)
    {
        var (actual, expected) = (await ReadAsync(received).ConfigureAwait(false), await ReadAsync(verified).ConfigureAwait(false));
        if (actual.AsSpan().SequenceEqual(expected))
        {
            return CompareResult.Equal;
        }

        // Another version of the encoder can write the same pixels in other bytes.
        var comparison = BitmapComparison.Compare(Load(expected), Load(actual));
        return comparison.IsEqual ? CompareResult.Equal : CompareResult.NotEqual(comparison.ToString());
    }

    private static void MarkDifferences(string path)
    {
        var (expected, actual) = ($"{path}.verified.png", $"{path}.received.png");
        if (File.Exists(expected) && File.Exists(actual))
        {
            BitmapComparison.Compare(Load(File.ReadAllBytes(expected)), Load(File.ReadAllBytes(actual))).CreateMarkedBitmap()?.Save(GetMarkedPath(path));
        }
    }

    private static string GetMarkedPath(string path) => $"{path}.received.marked.png";

    private static Bitmap Load(byte[] bytes) => Bitmap.Load(new MemoryStream(bytes));

    private static async Task<byte[]> ReadAsync(Stream stream)
    {
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy).ConfigureAwait(false);
        return copy.ToArray();
    }
}
