// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Settings.Sources;

/// <summary>The schemas that come with the app.</summary>
public static class Schemas
{
    /// <summary>Reads a schema.</summary>
    /// <param name="name">Its name, such as <c>look</c>.</param>
    /// <returns>The JSON.</returns>
    public static string Read(string name)
    {
        using var stream = typeof(Schemas).Assembly.GetManifestResourceStream($"{name}.json") ?? throw new ArgumentException($"There is no schema {name}.", nameof(name));
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
