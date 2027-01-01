// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;

namespace XenoAtom.UI.Mcp.Tool;

/// <summary>Opens the window of the inspector. It is a program and a package of its own, so an agent does not load what draws it.</summary>
internal static class InspectCommand
{
    /// <summary>The name of the command.</summary>
    public const string Name = "inspect";

    /// <summary>The variable with the path of another inspector, a program or a <c>.dll</c>.</summary>
    public const string ProgramVariable = "XENOATOM_UI_INSPECTOR";

    private const string Package = "XenoAtom.UI.Inspector";

    /// <summary>Starts the inspector, which ends when its window is open and goes on in another process.</summary>
    /// <param name="arguments">Its arguments, such as the name of an app.</param>
    /// <returns>Its exit code.</returns>
    public static async Task<int> RunAsync(IReadOnlyList<string> arguments)
    {
        var start = CreateStart(Environment.GetEnvironmentVariable(ProgramVariable), AppContext.BaseDirectory, GetVersion(), arguments);
        try
        {
            using var process = Process.Start(start)!;

            // Ctrl+C goes to both, and this ends after the other one.
            Console.CancelKeyPress += static (_, e) => e.Cancel = true;
            await process.WaitForExitAsync().ConfigureAwait(false);
            return process.ExitCode;
        }
        catch (Win32Exception exception)
        {
            await Console.Error.WriteLineAsync($"The inspector did not start with {start.FileName}: {exception.Message}").ConfigureAwait(false);
            return 1;
        }
    }

    /// <summary>Finds what to start.</summary>
    /// <param name="program">The value of <see cref="ProgramVariable"/>.</param>
    /// <param name="folder">The folder of this tool.</param>
    /// <param name="version">The version of this tool. The inspector has the same one.</param>
    /// <param name="arguments">The arguments of the inspector.</param>
    internal static ProcessStartInfo CreateStart(string? program, string folder, string version, IReadOnlyList<string> arguments)
    {
        if (string.IsNullOrEmpty(program))
        {
            program = FindInBuild(folder);
        }

        // The arguments go one by one, so none is read by a shell.
        var start = new ProcessStartInfo { UseShellExecute = false };
        if (program is null)
        {
            start.FileName = "dotnet";
            Add("tool", "exec", $"{Package}@{version}", "--");
        }
        else if (Path.GetExtension(program).Equals(".dll", StringComparison.OrdinalIgnoreCase))
        {
            start.FileName = "dotnet";
            Add(program);
        }
        else
        {
            start.FileName = program;
        }

        Add([.. arguments]);
        return start;

        void Add(params ReadOnlySpan<string> texts)
        {
            foreach (var text in texts)
            {
                start.ArgumentList.Add(text);
            }
        }
    }

    /// <summary>In a build of the repository there is no package, but the project of the inspector stands beside the one of this tool.</summary>
    private static string? FindInBuild(string folder)
    {
        // XenoAtom.UI.Mcp.Tool/bin/Release/net11.0
        var framework = new DirectoryInfo(Path.TrimEndingDirectorySeparator(folder));
        if (framework.Parent is not { Parent: { Name: "bin", Parent.Parent: { } source } } configuration)
        {
            return null;
        }

        var program = Path.Combine(source.FullName, Package, "bin", configuration.Name, framework.Name, $"{Package}.dll");
        return File.Exists(program) ? program : null;
    }

    private static string GetVersion()
    {
        // What stands behind the plus is the commit.
        var version = typeof(InspectCommand).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
        return version.IndexOf('+') is >= 0 and var end ? version[..end] : version;
    }
}
