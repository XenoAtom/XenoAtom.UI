// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.Reactive;
using XenoAtom.Reactive.Inspection;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Testing;

/// <summary>Finds what an application still waits for: each <c>AsyncState</c> that a visual reads and that has no result yet.</summary>
internal static class LoadingValues
{
    // Behind a visual are seldom more than some.
    private const int MostValues = 10_000;

    /// <summary>Describes them.</summary>
    /// <returns>Such as <c>AsyncState&lt;String&gt;.Value, read by TextBlock</c>. No value is in it.</returns>
    public static IReadOnlyList<string> Find(Application application)
    {
        var found = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var window in application.SystemWindows)
        {
            Visit(window);
            foreach (var layer in window.Layers)
            {
                Visit(layer);
            }
        }

        return [.. found];

        void Visit(Visual visual)
        {
            var seen = new HashSet<Binding>();
            foreach (var read in visual.GetRuns().SelectMany(ReactiveInspector.GetReads))
            {
                Follow(read, visual, seen);
            }

            // What is drawn together is recorded together, and belongs to the visual around it.
            if (visual.Group is { } group && ReferenceEquals(group.Root, visual))
            {
                foreach (var read in ReactiveInspector.GetReads(group))
                {
                    Follow(read, visual, seen);
                }
            }

            foreach (var child in visual.UntrackedChildren)
            {
                Visit(child);
            }
        }

        void Follow(Binding value, Visual reader, HashSet<Binding> seen)
        {
            if (!seen.Add(value) || seen.Count > MostValues)
            {
                return;
            }

            if (ReactiveInspector.TryGetValue(value, out var now) && now is IUnion { Value: Loading })
            {
                found.Add($"{SourceReader.GetName(value)}, read by {(SnapshotBuilder.IsSecret(reader) ? "something in a secret" : reader)}");
            }

            foreach (var source in SecretValues.GetSources(value))
            {
                Follow(source, reader, seen);
            }
        }
    }
}
