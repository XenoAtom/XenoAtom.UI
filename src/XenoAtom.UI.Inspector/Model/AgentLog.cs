// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Mcp;
using XenoAtom.UI.Mcp.Agents;

namespace XenoAtom.UI.Inspector.Model;

/// <summary>Something that an agent has done.</summary>
/// <param name="Agent">Who it was.</param>
/// <param name="Step">What it was.</param>
internal sealed record AgentWork(AgentInfo Agent, AgentStep Step);

/// <summary>Who is connected to an app, and what the agents have done since the inspector looks. The app itself keeps only the last steps of those that are still there.</summary>
internal sealed class AgentLog
{
    private const int MaxWork = 10_000;

    private readonly State<IReadOnlyList<AgentEntry>> _connected = new([]);
    private readonly State<int> _version = new(0);

    // By their start.
    private readonly List<AgentWork> _work = [];

    /// <summary>Gets who is connected beside this inspector.</summary>
    public IReadOnlyList<AgentEntry> Connected => _connected.Value;

    /// <summary>Gets what the agents have done, by the time of its start.</summary>
    public IReadOnlyList<AgentWork> Work
    {
        get
        {
            _ = _version.Value;
            return _work;
        }
    }

    /// <summary>Gets the agents that have done something, also those that have gone.</summary>
    public IReadOnlyList<AgentInfo> Workers => [.. Work.Select(static work => work.Agent).DistinctBy(static agent => agent.Number)];

    /// <summary>Gets the number of the color of an agent.</summary>
    public static int GetColor(AgentInfo agent) => AgentNames.FindColor(agent.ColorName);

    /// <summary>Gets what the agents did in a window at some time.</summary>
    public IEnumerable<AgentWork> Find(string window, long start, long end)
        => Work.Where(work => work.Step.Window == window && work.Step.Start <= end && !(work.Step.End < start));

    /// <summary>Adds what the app has told.</summary>
    public void Add(AgentList list)
    {
        var hasNew = Close(list.Agents);
        foreach (var entry in list.Agents)
        {
            foreach (var step in entry.Agent.ColorName.Length > 0 ? entry.Steps : [])
            {
                hasNew |= Add(new AgentWork(entry.Agent, step));
            }
        }

        if (_work.Count > MaxWork)
        {
            _work.RemoveRange(0, _work.Count - (MaxWork * 9 / 10));
        }

        // Who has not said its name has not done anything yet.
        _connected.Value = [.. list.Agents.Where(entry => entry.Agent.Number != list.Own && entry.Agent.Name.Length > 0)];
        if (hasNew)
        {
            _version.Value++;
        }
    }

    /// <summary>The connection has ended. What was done stays.</summary>
    public void End()
    {
        _connected.Value = [];
        if (Close([]))
        {
            _version.Value++;
        }
    }

    /// <summary>Ends what agents did that have gone: nobody tells when it was over.</summary>
    private bool Close(IReadOnlyList<AgentEntry> connected)
    {
        var hasNew = false;
        for (var i = 0; i < _work.Count; i++)
        {
            if (_work[i] is { Step.End: null } work && !connected.Any(entry => entry.Agent.Number == work.Agent.Number))
            {
                _work[i] = work with { Step = work.Step with { End = work.Step.Start } };
                hasNew = true;
            }
        }

        return hasNew;
    }

    private bool Add(AgentWork work)
    {
        var i = _work.Count;
        for (; i > 0 && _work[i - 1].Step.Start >= work.Step.Start; i--)
        {
            if (_work[i - 1] is var known && known.Agent.Number == work.Agent.Number && known.Step.Start == work.Step.Start)
            {
                _work[i - 1] = work;
                return known != work;
            }
        }

        _work.Insert(i, work);
        return true;
    }
}
