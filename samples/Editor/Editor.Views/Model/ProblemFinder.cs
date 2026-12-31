// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using Files.Views;
using XenoAtom.UI;
using XenoAtom.UI.Text;

namespace Editor.Model;

/// <summary>A problem of an open text, with the place that a person reads.</summary>
/// <param name="Text">The open text.</param>
/// <param name="Problem">What is wrong.</param>
/// <param name="Line">The number of the line, from 1.</param>
/// <param name="Column">The number of the character in it, from 1.</param>
public sealed record FoundProblem(OpenText Text, TextProblem Problem, int Line, int Column);

/// <summary>What was found in a text.</summary>
/// <param name="Text">The text as it was then.</param>
/// <param name="Items">The problems, in their order.</param>
public sealed record FoundProblems(TextSnapshot Text, IReadOnlyList<FoundProblem> Items)
{
    /// <summary>Gets the ones of a text that nobody has looked at.</summary>
    public static FoundProblems None { get; } = new(TextSnapshot.Empty, []);
}

/// <summary>Looks for problems in the open texts, a moment after the last key. A word that is not written to its end is no problem yet.</summary>
internal sealed class ProblemFinder : IDisposable
{
    private const int LongestText = 8 * 1024 * 1024;

    private static readonly TimeSpan s_pause = TimeSpan.FromMilliseconds(400);

    private readonly EditorSession _session;
    private readonly Dictionary<OpenText, Entry> _entries = [];
    private readonly Follower<OpenText[]> _follower;

    public ProblemFinder(EditorSession session)
    {
        _session = session;
        _follower = new Follower<OpenText[]>(() => [.. session.Texts], Follow).Start();
    }

    public void Dispose()
    {
        _follower.Dispose();
        Follow([]);
    }

    private void Follow(OpenText[] texts)
    {
        foreach (var (text, entry) in _entries.Where(entry => !texts.Contains(entry.Key)).ToArray())
        {
            entry.Follower?.Dispose();
            entry.Asked++;
            _entries.Remove(text);
        }

        foreach (var text in texts)
        {
            if (!_entries.ContainsKey(text))
            {
                var entry = _entries[text] = new Entry();
                entry.Follower = new Follower<(int, bool, FileKind)>(() => (text.Document.Version, text.Document.IsReadOnly, text.Kind), state => CheckLater(text, entry, isReadOnly: state.Item2)).Start();
            }
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void CheckLater(OpenText text, Entry entry, bool isReadOnly)
    {
        var asked = ++entry.Asked;
        if (isReadOnly || text.Kind.Checker is null)
        {
            text.Problems = FoundProblems.None;
            return;
        }

        // The first look is at a whole file, and nobody writes yet.
        if (entry.IsChecked)
        {
            await Task.Delay(s_pause, _session.Time);
        }

        if (asked != entry.Asked || text.Kind.Checker is not { } checker)
        {
            return;
        }

        entry.IsChecked = true;
        var snapshot = text.Document.CurrentSnapshot;
        var found = snapshot.Length > LongestText ? FoundProblems.None : await DiskThread.Run(() => new FoundProblems(snapshot, [.. checker(snapshot.ToString()).Select(problem => Locate(text, snapshot, problem))]));
        if (asked == entry.Asked)
        {
            text.Problems = found;
        }
    }

    private static FoundProblem Locate(OpenText text, TextSnapshot snapshot, TextProblem problem)
    {
        var index = snapshot.GetLineIndex(problem.Start);
        return new FoundProblem(text, problem, index + 1, problem.Start - snapshot.GetLine(index).Start + 1);
    }

    private sealed class Entry
    {
        public Run? Follower;
        public int Asked;
        public bool IsChecked;
    }
}
