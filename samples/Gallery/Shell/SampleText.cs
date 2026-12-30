// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Gallery.Shell;

/// <summary>Reads the file of a sample, which is in the program.</summary>
internal static class SampleText
{
    /// <summary>Gets the code of a sample without what each file has: the license, the namespace, the names that it uses and the comment.</summary>
    public static string Read(string file)
    {
        using var stream = typeof(SampleText).Assembly.GetManifestResourceStream(file) ?? throw new ArgumentException($"There is no sample {file}.", nameof(file));
        using var reader = new StreamReader(stream);
        var text = reader.ReadToEnd().ReplaceLineEndings("\n");
        return text[text.IndexOf("internal static class", StringComparison.Ordinal)..].TrimEnd();
    }
}
