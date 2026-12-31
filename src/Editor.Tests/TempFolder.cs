// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;

namespace Editor.Tests;

/// <summary>A folder of its own, which goes with the test.</summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder() => Path = Directory.CreateTempSubdirectory("xaui-editor-").FullName;

    public string Path { get; }

    public string Write(string way, string text)
    {
        var path = System.IO.Path.Join(Path, way);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>Runs git in a folder and gives back what it says.</summary>
    public static string RunGit(string folder, params ReadOnlySpan<string> arguments)
    {
        var start = new ProcessStartInfo("git", [.. arguments]) { WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true };
        using var git = Process.Start(start)!;
        var error = git.StandardError.ReadToEndAsync();
        var text = git.StandardOutput.ReadToEnd();
        git.WaitForExit();
        Assert.AreEqual(0, git.ExitCode, error.Result);
        return text;
    }

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
