// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>Where the three systems keep the files of an application.</summary>
internal static class SdlFolders
{
    public static AppIdentity GetIdentity(string appId) => new(appId)
    {
        SettingsFolder = Combine(Get(Environment.SpecialFolder.ApplicationData), appId),
        CacheFolder = OperatingSystem.IsWindows()
            ? Combine(Get(Environment.SpecialFolder.LocalApplicationData), appId, "Cache")
            : OperatingSystem.IsMacOS()
                ? Combine(Get(Environment.SpecialFolder.UserProfile), "Library", "Caches", appId)
                : Environment.GetEnvironmentVariable("XDG_CACHE_HOME") is { Length: > 0 } cache && Path.IsPathRooted(cache)
                    ? Combine(cache, appId)
                    : Combine(Get(Environment.SpecialFolder.UserProfile), ".cache", appId),
    };

    private static string Get(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);

    // A service can have no folder of a user.
    private static string? Combine(string folder, params ReadOnlySpan<string> names) => folder.Length > 0 ? Path.Combine([folder, .. names]) : null;
}
