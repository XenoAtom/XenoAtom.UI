// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>What each window system has to do, here with the windows of SDL on a real one.</summary>
internal static class PlatformChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("platform", DoesWhatItMust)];

    private static void DoesWhatItMust(CheckOptions options)
    {
        if (!options.IsSoftware && !OperatingSystem.IsMacOS())
        {
            throw new CheckSkippedException("Vulkan by software would compile its pipelines for each test. \"software\" runs them.");
        }

        List<string> failures = [];
        foreach (var name in PlatformTests.Names)
        {
            try
            {
                if (!PlatformTests.Run(name, () => options.IsSoftware ? Desktop.Software : Desktop.Vulkan))
                {
                    Console.WriteLine($"         platform: nothing to check for \"{name}\".");
                }
            }
            catch (Exception exception)
            {
                failures.Add($"{name}: {(exception is TestFailedException ? exception.Message : exception)}");
            }
        }

        if (failures.Count > 0)
        {
            throw new CheckFailedException(string.Join("\n         ", failures));
        }
    }
}
