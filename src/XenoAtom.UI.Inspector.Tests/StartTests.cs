// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Mcp;
using XenoAtom.UI.Tools;

namespace XenoAtom.UI.Inspector.Tests;

/// <summary>The start of the tools and the samples, which share one file.</summary>
[TestClass]
public sealed class StartTests
{
    [TestMethod]
    public void AgentsAndTheStart_MeanTheSameVariable() => Assert.AreEqual(RunningApp.StartVariable, ToolStart.AgentVariable);
}
