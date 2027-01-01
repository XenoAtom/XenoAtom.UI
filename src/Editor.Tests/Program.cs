// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.CommandLine;

namespace Editor.Tests;

/// <summary>The tests run in the host of the tests. Started by itself, this program is the app without a window, which a test ends at any moment.</summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        var isChild = false;
        string? folder = null;
        string? scene = null;
        var commandApp = new CommandApp("Editor.Tests", "Headless child host for Editor crash-recovery tests.")
        {
            { "child", "Runs the headless child app.", _ => isChild = true },
            new HelpOption(),
            { "<folder>", "The folder for the child app.", v => folder = v },
            { "<scene>", "The scene to run.", v => scene = v },
            (_, _) => ValueTask.FromResult(isChild ? ChildApp.Run(folder!, scene!) : 1),
        };
        return commandApp.RunAsync(args).AsTask().GetAwaiter().GetResult();
    }
}
