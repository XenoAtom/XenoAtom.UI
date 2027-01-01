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
        string? folder = null;
        string? scene = null;
        var commandApp = new CommandApp("Editor.Tests", "Run the editor without a window, for a test that ends it at any moment")
        {
            new CommandUsage(),
            "",
            "Options:",
            new HelpOption(),
            "",
            "Arguments:",
            { "<folder>", "Folder of the app", v => folder = v },
            { "<scene>", "What the app does: write, save, full", v => scene = v, Validate.OneOf("write", "save", "full") },
            (_, _) => ValueTask.FromResult(ChildApp.Run(folder!, scene!)),
        };
        return commandApp.RunAsync(args).AsTask().GetAwaiter().GetResult();
    }
}
