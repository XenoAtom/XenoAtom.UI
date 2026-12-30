// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Mcp;
using XenoAtom.UI.Mcp.Offline;

/// <summary>
/// Runs an application without a window. .NET calls it before <c>Main</c> when the variable <c>DOTNET_STARTUP_HOOKS</c> has the name of this assembly, and nobody else does. So it needs
/// the package of the endpoint beside the application, and a native program cannot be started in this way.
/// </summary>
/// <remarks>.NET looks for this name, outside of each namespace.</remarks>
internal static class StartupHook
{
    /// <summary>The variable of .NET with the names of assemblies, separated as paths are.</summary>
    internal const string HooksVariable = "DOTNET_STARTUP_HOOKS";

    /// <summary>The variable with the <see cref="OfflineOptions"/>. Only this hook reads it.</summary>
    internal const string OptionsVariable = "XENOATOM_UI_OFFLINE";

    internal const string Name = "XenoAtom.UI.Mcp";

    /// <summary>Gets the value of <see cref="HooksVariable"/> with this hook.</summary>
    internal static string Hooks => Environment.GetEnvironmentVariable(HooksVariable) is { Length: > 0 } others ? $"{Name}{Path.PathSeparator}{others}" : Name;

    public static void Initialize()
    {
        var options = OfflineOptions.Read(Environment.GetEnvironmentVariable(OptionsVariable));

        // They are for this process, and not for a program that it starts.
        var others = string.Join(Path.PathSeparator, (Environment.GetEnvironmentVariable(HooksVariable) ?? "").Split(Path.PathSeparator).Where(static name => name != Name));
        Environment.SetEnvironmentVariable(HooksVariable, others.Length == 0 ? null : others);
        Environment.SetEnvironmentVariable(OptionsVariable, null);
        Application.Replacement = info =>
        {
            var clock = new OfflineClock();
            return (new OfflinePlatform(options, clock), info with { TimeProvider = clock });
        };
    }
}
