// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;

namespace Files.Sources;

/// <summary>What one disk that is only played can do.</summary>
/// <param name="number">Its number.</param>
/// <param name="isCaseSensitive">Whether <c>a</c> and <c>A</c> are two names, and also an <c>é</c> that is written in two ways.</param>
internal sealed class PracticeDisk(ulong number, bool isCaseSensitive)
{
    public ulong Number => number;

    public IEqualityComparer<string> Names { get; } = isCaseSensitive ? StringComparer.Ordinal : new LooseNames();

    /// <summary>Gets or sets how many bytes it can have.</summary>
    public long Capacity { get; set; } = long.MaxValue;

    /// <summary>Gets how many it has.</summary>
    public long Used { get; internal set; }

    /// <summary>Gets or sets whether it has a trash.</summary>
    public bool HasTrash { get; set; } = true;

    /// <summary>Gets or sets whether each file has a number of its own. Otherwise an empty one has none, as on a stick.</summary>
    public bool HasNumbers { get; set; } = true;

    /// <summary>Gets or sets whether it allows only names that a disk of Windows allows.</summary>
    public bool IsStrict { get; set; }

    /// <summary>Gets or sets whether somebody has pulled it out.</summary>
    public bool IsAway { get; set; }

    private sealed class LooseNames : IEqualityComparer<string>
    {
        public bool Equals(string? x, string? y) => x is null || y is null ? x == y : Get(x) == Get(y);

        public int GetHashCode(string name) => Get(name).GetHashCode(StringComparison.Ordinal);

        private static string Get(string name) => name.Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }
}
