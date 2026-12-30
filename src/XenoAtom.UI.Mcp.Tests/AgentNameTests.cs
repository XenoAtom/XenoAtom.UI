// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Mcp.Agents;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>By what people tell agents apart. The names come from outside.</summary>
[TestClass]
public class AgentNameTests
{
    [TestMethod]
    [DataRow(null, "Agent")]
    [DataRow(" \t ", "Agent")]
    [DataRow("  Claude:\n tests\tof  the dialog ", "Claude: tests of the dialog")]
    [DataRow("a\u202Eb\u200Bc\u0007d", "abc d")]
    public void ANameIsOneLineOfWhatCanBeSeen(string? given, string expected) => Assert.AreEqual(expected, AgentNames.Clean(given));

    [TestMethod]
    public void ALongNameIsCut_AndNoCharacterIsBroken()
    {
        Assert.AreEqual(AgentNames.MaxLength, AgentNames.Clean(new string('x', 1000)).Length);
        var name = AgentNames.Clean(string.Concat(Enumerable.Repeat("👩‍🚀", 100)));
        Assert.IsLessThanOrEqualTo(AgentNames.MaxLength, name.Length);
        Assert.IsFalse(char.IsHighSurrogate(name[^1]), name);
    }

    [TestMethod]
    public void EachHasItsNameAndItsColor()
    {
        using var scope = new ToolScope(ToolTests.CreateCounter);
        var desk = AgentDesk.Get(scope.App.Application);
        string[] names = ["Claude: tests of the dialog", "Codex", "claude: the docs", "Cc", ": x", "é", "→", "Claude"];
        var agents = names.Select(name =>
        {
            var agent = desk.Join();
            desk.Introduce(agent, name, isPerson: false);
            return agent;
        }).ToArray();
        Assert.AreEqual("Claude|Codex|claude 2|Cc|: x|é|→|Claude 3", string.Join('|', agents.Select(static agent => agent.ShortName)));
        Assert.AreEqual("Claude: tests of the dialog|Codex|claude 2: the docs|Cc|: x|é|→|Claude 3", string.Join('|', agents.Select(static agent => agent.Name)));
        Assert.AreEqual(names.Length, agents.Select(static agent => agent.Color).Distinct().Count());

        // One that leaves gives its color to the next one. A new name keeps the color.
        var color = agents[1].Color;
        desk.Leave(agents[1]);
        var next = desk.Join();
        desk.Introduce(next, "Otto", isPerson: false);
        Assert.AreEqual(color, next.Color);
        desk.Introduce(next, "Zoe", isPerson: false);
        Assert.AreEqual((color, "Zoe"), (next.Color, next.Name));
    }
}
