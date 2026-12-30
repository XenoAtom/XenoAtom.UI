// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Inspection;

namespace XenoAtom.UI;

public partial class Visual
{
    private string? _id;

    /// <summary>
    /// Gets or sets a name for code, such as <c>"save"</c>. Nobody sees it and nobody translates it, so a test of an app in several languages finds a
    /// visual by it. It is unique in a window.
    /// </summary>
    /// <exception cref="ArgumentException">The value is empty.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public string? Id
    {
        get => _id;
        set
        {
            VerifyAccess();
            if (value is "")
            {
                throw new ArgumentException("An id is not empty. Without one it is null.", nameof(value));
            }

            _id = value;
        }
    }

    /// <summary>Gets how often this visual has left a window. See <see cref="NodeRef.Version"/>.</summary>
    internal int NodeVersion { get; private set; }

    /// <summary>Gets what was set on this visual with <c>Use</c>, or <see langword="null"/>.</summary>
    internal StyleScope? OwnScope => _ownScope;

    /// <summary>Gets the answer with which this visual got its place, or any other one that it has given.</summary>
    internal SizeHints GetLastHints()
    {
        var hints = default(SizeHints);
        foreach (var measure in _measures.AsSpan())
        {
            if (measure.HasResult && measure.Askers != 0)
            {
                hints = measure.Result;
                if ((measure.Askers & (1u << Phases.MeasureRun.ArrangeAsker)) != 0)
                {
                    break;
                }
            }
        }

        return hints;
    }

    /// <summary>Gets the runs of this visual alone. What it draws is recorded with others, see <see cref="Group"/>.</summary>
    internal virtual IEnumerable<Run> GetRuns()
    {
        var runs = new List<Run>();
        foreach (var measure in _measures.AsSpan())
        {
            if (measure.HasResult)
            {
                runs.Add(measure);
            }
        }

        if (_arrange is not null)
        {
            runs.Add(_arrange);
        }

        return runs;
    }

    /// <summary>Gets the value by which the outside knows this visual. It has to be in a window.</summary>
    internal NodeRef GetNodeRef() => new(Window!.GetNumber(this), NodeVersion);
}
