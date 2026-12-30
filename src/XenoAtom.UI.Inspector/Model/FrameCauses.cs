// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Model;

/// <summary>What has led to a scene.</summary>
/// <param name="Scene">The scene.</param>
/// <param name="Changes">The changes, and the scene at the end. There are none when the app had forgotten them.</param>
internal sealed record FrameCauses(long Scene, IReadOnlyList<ChangeInfo> Changes)
{
    /// <summary>Gets the groups that were drawn again for it, the largest one first.</summary>
    public IReadOnlyList<ChangeInfo> Groups { get; } = [.. Changes.Where(static change => change is { Kind: nameof(ChangeKind.Run), Run: nameof(RunKind.Record), Visuals: > 0 }).OrderByDescending(static change => change.Visuals)];

    /// <summary>Gets the changes as lines, each cause above what it has caused. A node in it is a number in brackets.</summary>
    public IReadOnlyList<string> GetLines() => Changes.Count == 0 ? [] : ChangeWriter.Write([.. Changes.Select(CreateEntry)]).Split('\n', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Writes one change.</summary>
    public static string Write(ChangeInfo change) => ChangeWriter.Write(CreateEntry(change));

    // A newer app can have names that this inspector does not know. They are the first ones of their enum then.
    private static ChangeEntry CreateEntry(ChangeInfo change) => new()
    {
        Number = change.Number,
        Cause = change.Cause,
        Kind = Parse<ChangeKind>(change.Kind),
        Target = ParseNode(change.Target),
        Subject = change.Subject,
        Id = change.Id,
        Name = change.Name,
        OldValue = change.OldValue,
        NewValue = change.NewValue,
        IsSecret = change.IsSecret,
        Run = Parse<RunKind>(change.Run),
        Writer = Parse<RunKind>(change.Writer),
        WriterTarget = ParseNode(change.WriterTarget),
        IsRepeat = change.IsRepeat,
        Visuals = change.Visuals,
        Scene = change.Scene,
        Time = TimeSpan.FromMicroseconds(change.Time),
        Window = change.Window,
    };

    private static T Parse<T>(string? name) where T : struct, Enum => Enum.TryParse<T>(name, out var value) && Enum.IsDefined(value) ? value : default;

    private static NodeRef ParseNode(string? node) => int.TryParse(node, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? new NodeRef(number, 0) : default;
}
