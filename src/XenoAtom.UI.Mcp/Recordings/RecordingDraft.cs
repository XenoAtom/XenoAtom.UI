// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Model;

/// <summary>What could be saved now, with all texts. A person sees these before anything is written.</summary>
/// <param name="Recording">The recording with all its texts.</param>
/// <param name="HasApp">Whether the app has just told its values and messages. Without it nobody knows which of them have become a secret, so there are none.</param>
internal sealed record RecordingDraft(Recording Recording, bool HasApp)
{
    /// <summary>Gets the app of which it was made.</summary>
    public AppRun? Run { get; init; }

    /// <summary>Gets the ids of the visuals, and the names that the app has given to values such as a <c>State</c>.</summary>
    public IReadOnlyList<string> Names =>
    [
        .. Recording.Nodes.Select(static node => node.Id).Concat(Recording.Changes.Select(static change => change.Id))
            .Concat(Recording.Changes.Where(static change => GetType(change.Subject) != change.Subject).Select(static change => change.Subject))
            .OfType<string>().Distinct().Order(StringComparer.Ordinal),
    ];

    /// <summary>Gets the values that were written, and the keys that somebody has pressed.</summary>
    public IReadOnlyList<string> Values => [.. Recording.Changes.Where(HasValue).Select(FrameCauses.Write).Distinct()];

    public IReadOnlyList<string> Messages => Recording.Messages;

    /// <summary>Removes what an app has shown or a user has typed from a change. A run has only the size that it has measured.</summary>
    public static ChangeInfo WithoutValues(ChangeInfo change) => change.Kind == nameof(ChangeKind.Run) ? change : change with
    {
        OldValue = null,
        NewValue = null,

        // KeyDown H: many of them are a text.
        Name = change.Kind == nameof(ChangeKind.Input) && change.Name is { } name && name.IndexOf(' ', StringComparison.Ordinal) is > 0 and var end ? name[..end] : change.Name,
    };

    /// <summary>Cuts a text to what a file can have.</summary>
    public static string Cut(string text) => text.Length <= RecordingFile.MaxTextLength ? text : $"{text.AsSpan(0, RecordingFile.MaxTextLength - 2)}…";

    /// <summary>Gets whether something that a person may not want to give away is in a change.</summary>
    private static bool HasValue(ChangeInfo change) => (change.OldValue ?? change.NewValue) is not null || WithoutValues(change).Name != change.Name;

    /// <summary>Gets the type from <c>State&lt;Int32&gt; "count"</c>. The type is in the program, and the name can come from anywhere.</summary>
    private static string GetType(string subject) => subject.IndexOf(" \"", StringComparison.Ordinal) is >= 0 and var end ? subject[..end] : subject;

    /// <summary>Creates what is written.</summary>
    /// <param name="parts">The texts that a person wants to have in it.</param>
    /// <param name="now">What the app tells right before the writing. A text that it does not tell any more can be a secret now, so it is left out.</param>
    public Recording Create(RecordingTexts parts, RecordingDraft now)
    {
        var hasNames = parts.HasFlag(RecordingTexts.Names);
        var values = parts.HasFlag(RecordingTexts.Values) && now.HasApp ? now.Recording.Changes.ToDictionary(static change => change.Number) : [];
        var messages = parts.HasFlag(RecordingTexts.Messages) && now.HasApp ? now.Recording.Messages.ToHashSet() : [];
        return Recording with
        {
            Changes = [.. Recording.Changes.Select(change =>
            {
                var told = values.TryGetValue(change.Number, out var same) && !same.IsSecret && (same.Name, same.OldValue, same.NewValue) == (change.Name, change.OldValue, change.NewValue);
                var written = told ? change : WithoutValues(change);
                return hasNames ? written : written with { Id = null, Subject = GetType(written.Subject) };
            })],
            Messages = [.. Recording.Messages.Where(messages.Contains)],
            Nodes = hasNames ? Recording.Nodes : [.. Recording.Nodes.Select(static node => node with { Id = null })],
        };
    }

    public static RecordedFrames CreateFrames(FrameHistory history, int max)
    {
        var frames = history.Frames.Skip(Math.Max(0, history.Frames.Count - max)).ToArray();

        // Without its first frame the work for a scene is in none of the others. Who reads the file would give it to the next one.
        return new RecordedFrames(
            history.Window,
            [.. frames.Select(static frame => frame.Work).OfType<SceneInfo>().DistinctBy(static scene => scene.Scene).OrderBy(static scene => scene.Scene)],
            [.. frames.Select(static frame => frame.Frame)],
            [.. frames.Where(static frame => frame.GpuTime is not null).Select(static frame => new FrameTime(frame.Key, frame.GpuTime!.Value))],
            [.. frames.Where(static frame => frame.ShownTime is not null).Select(static frame => new FrameTime(frame.Key, frame.ShownTime!.Value))]);
    }

    public static RecordedNode CreateNode(NodeInfo node) => new(node.Number, node.Parent, node.Type, node.Role, node.Bounds, node.Id);

    /// <summary>Gets a name for the file.</summary>
    public string GetFileName()
    {
        var name = string.Concat(Recording.App.Select(static c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' or '.' ? c : '-')).Trim(' ', '.');
        return string.Create(CultureInfo.InvariantCulture, $"{(name.Length == 0 ? "app" : name)}.{RecordingFile.Extension}");
    }
}

/// <summary>Texts of an app that a recording can have.</summary>
[Flags]
internal enum RecordingTexts
{
    None = 0,
    Names = 1,
    Values = 2,
    Messages = 4,
}
