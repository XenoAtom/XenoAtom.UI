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
    /// <summary>Describes them.</summary>
    /// <returns>Such as <c>AsyncState&lt;String&gt;.Value, read by TextBlock</c>. No value is in it.</returns>
    public static IReadOnlyList<string> Find(Application application)
    {
        var found = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var window in application.Windows)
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
            foreach (var read in visual.GetRuns().SelectMany(ReactiveInspector.GetReads))
            {
                Add(read, visual);
                foreach (var behind in SecretValues.GetBehind(read))
                {
                    Add(behind, visual);
                }
            }

            foreach (var child in visual.UntrackedChildren)
            {
                Visit(child);
            }
        }

        void Add(Binding value, Visual reader)
        {
            if (ReactiveInspector.TryGetValue(value, out var now) && now is IUnion { Value: Loading })
            {
                found.Add($"{SourceReader.GetName(value)}, read by {reader}");
            }
        }
    }
}
