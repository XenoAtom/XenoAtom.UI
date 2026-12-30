// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Phases;

/// <summary>The answers of a visual. Nearly all visuals have one, so each answer knows the next one, and the visual needs no array.</summary>
internal struct MeasureRuns
{
    private MeasureRun? _first;

    public readonly int Count => _first is null ? 0 : _first.Index + 1;

    /// <summary>Adds an answer, whose index is <see cref="Count"/>.</summary>
    public void Add(MeasureRun run)
    {
        run.Next = _first;
        _first = run;
    }

    public void Clear() => _first = null;

    public readonly Enumerator GetEnumerator() => new(_first);

    public struct Enumerator(MeasureRun? next)
    {
        private MeasureRun? _next = next;

        public MeasureRun Current { get; private set; } = null!;

        public bool MoveNext()
        {
            if (_next is null)
            {
                return false;
            }

            (Current, _next) = (_next, _next.Next);
            return true;
        }
    }
}
