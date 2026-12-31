// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Mcp.Agents;

/// <summary>What an agent has done.</summary>
/// <param name="What">What it was, such as <c>press</c>. It never has a text that was written.</param>
/// <param name="Node">The node, or <see langword="null"/>.</param>
/// <param name="Window">The window.</param>
/// <param name="Start">When it began, on the clock of the application.</param>
/// <param name="End">When it ended, or <see langword="null"/> while it goes on.</param>
internal sealed record AgentAct(string What, string? Node, string Window, TimeSpan Start, TimeSpan? End);

/// <summary>Somebody who is connected to the endpoint. Only <see cref="AgentDesk"/> changes it, in its lock.</summary>
internal sealed class Agent(int number)
{
    /// <summary>The largest number of <see cref="Acts"/>.</summary>
    public const int MaxActs = 200;

    private readonly Lock _placeLock = new();
    private (Window Window, PointF64 Place)? _lastPlace;
    private string? _interruption;

    /// <summary>Gets the number of the connection.</summary>
    public int Number { get; } = number;

    /// <summary>Gets or sets the name, which no other one has.</summary>
    public string Name { get; set; } = AgentNames.Unknown;

    /// <summary>Gets or sets the part of the name that stands beside its pointer, which no other one has.</summary>
    public string ShortName { get; set; } = AgentNames.Unknown;

    /// <summary>Gets or sets the number of its color.</summary>
    public int Color { get; set; }

    /// <summary>Gets or sets whether it is a tool that a person uses, such as the inspector. It has no pointer.</summary>
    public bool IsPerson { get; set; }

    /// <summary>Gets or sets whether it has said who it is. Before that it has no pointer.</summary>
    public bool IsKnown { get; set; }

    /// <summary>Keeps why its last gesture was canceled between two calls, until a call says it.</summary>
    public void Interrupt(string reason) => Interlocked.Exchange(ref _interruption, reason);

    /// <summary>Gets why its last gesture was canceled between two calls, once.</summary>
    public string? TakeInterruption() => Interlocked.Exchange(ref _interruption, null);

    /// <summary>Gets or sets where the application had the pointer last because of this agent. Any thread can ask.</summary>
    public (Window Window, PointF64 Place)? LastPlace
    {
        get
        {
            lock (_placeLock)
            {
                return _lastPlace;
            }
        }

        set
        {
            lock (_placeLock)
            {
                _lastPlace = value;
            }
        }
    }

    /// <summary>Gets what it has done last, the oldest first.</summary>
    public List<AgentAct> Acts { get; } = [];
}
