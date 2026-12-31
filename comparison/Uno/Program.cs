// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Uno.UI.Hosting;

namespace Compare;

internal static class Program
{
    public static string[] Arguments { get; private set; } = [];

    [STAThread]
    public static void Main(string[] args)
    {
        Arguments = args;
        UnoPlatformHostBuilder.Create()
            .App(static () => new App())
            .UseX11(b => b.ForceRenderingBackend(Sample.UsesGpu(args) ? X11RenderingBackend.Vulkan : X11RenderingBackend.Software))
            .UseMacOS()
            .UseWin32()
            .Build()
            .Run();
    }
}
