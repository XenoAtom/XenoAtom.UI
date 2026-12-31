// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Editor.Tests;

/// <summary>The tests run in the host of the tests. Started by itself, this program is the app without a window, which a test ends at any moment.</summary>
internal static class Program
{
    private static int Main(string[] args) => args is ["--child", var folder, var scene] ? ChildApp.Run(folder, scene) : 1;
}
