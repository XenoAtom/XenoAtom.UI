// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.ComponentModel;
using System.Diagnostics;

namespace Videos;

/// <summary>Runs other programs. On Windows and Linux none of them goes on when this tool ends, also when somebody kills it.</summary>
internal static class ProcessRunner
{
    /// <summary>Runs a program to its end and returns what it has written to its output.</summary>
    /// <param name="program">The program.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <param name="cancellationToken">Ends the program.</param>
    /// <param name="allowsFailure">Whether the output is also wanted when the program has ended with an error.</param>
    /// <exception cref="VideosException">It is not installed, or it has ended with an error.</exception>
    public static async Task<string> RunAsync(string program, IEnumerable<string> arguments, CancellationToken cancellationToken, bool allowsFailure = false)
    {
        ProcessTextOutput result;
        try
        {
            result = await Process.RunAndCaptureTextAsync(CreateStart(program, arguments), cancellationToken);
        }
        catch (Win32Exception exception)
        {
            throw CreateMissing(program, exception);
        }

        return result.ExitStatus.ExitCode == 0 || allowsFailure
            ? result.StandardOutput
            : throw new VideosException($"{Path.GetFileNameWithoutExtension(program)} has ended with the code {result.ExitStatus.ExitCode}:\n{GetEnd(result.StandardError + result.StandardOutput)}");
    }

    /// <summary>Starts a program that goes on beside this one. The caller reads its output.</summary>
    /// <exception cref="VideosException">It is not installed.</exception>
    public static Process Start(ProcessStartInfo start)
    {
        try
        {
            return Process.Start(start)!;
        }
        catch (Win32Exception exception)
        {
            throw CreateMissing(start.FileName, exception);
        }
    }

    /// <summary>Describes how to start a program whose output is read.</summary>
    public static ProcessStartInfo CreateStart(string program, IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true, RedirectStandardError = true };
        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
        {
            start.KillOnParentExit = true;
        }

        return start;
    }

    /// <summary>Gets the last lines of a long text.</summary>
    public static string GetEnd(string text, int lines = 20) => string.Join('\n', text.ReplaceLineEndings("\n").Trim().Split('\n').TakeLast(lines));

    private static VideosException CreateMissing(string program, Win32Exception exception)
        => new($"{program} cannot be started. Is it installed, and in the PATH? {exception.Message}", exception);
}
