// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Mcp.Tool;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>Which program <c>inspect</c> starts.</summary>
[TestClass]
public class InspectCommandTests
{
    [TestMethod]
    public void ThePackageOfTheSameVersion()
    {
        var start = InspectCommand.CreateStart(program: null, Path.GetTempPath(), "0.3.1-alpha.2", ["My app", "--renderer=Software"]);
        Assert.AreEqual("dotnet", start.FileName);
        CollectionAssert.AreEqual(new[] { "tool", "exec", "XenoAtom.UI.Inspector@0.3.1-alpha.2", "--", "My app", "--renderer=Software" }, start.ArgumentList);
    }

    [TestMethod]
    public void AnotherProgram()
    {
        var start = InspectCommand.CreateStart("/tools/inspector", Path.GetTempPath(), "1.0.0", ["4711"]);
        Assert.AreEqual("/tools/inspector", start.FileName);
        CollectionAssert.AreEqual(new[] { "4711" }, start.ArgumentList);

        start = InspectCommand.CreateStart("/tools/inspector.dll", Path.GetTempPath(), "1.0.0", []);
        Assert.AreEqual("dotnet", start.FileName);
        CollectionAssert.AreEqual(new[] { "/tools/inspector.dll" }, start.ArgumentList);
    }

    [TestMethod]
    public void TheProjectBesideTheToolInABuild()
    {
        var source = Directory.CreateTempSubdirectory("xaui-inspect-");
        try
        {
            var tool = Path.Combine(source.FullName, "XenoAtom.UI.Mcp.Tool", "bin", "Release", "net11.0") + Path.DirectorySeparatorChar;
            var program = Path.Combine(source.FullName, "XenoAtom.UI.Inspector", "bin", "Release", "net11.0", "XenoAtom.UI.Inspector.dll");
            Directory.CreateDirectory(Path.GetDirectoryName(program)!);
            Assert.AreEqual("tool", InspectCommand.CreateStart(program: null, tool, "1.0.0", []).ArgumentList[0]);
            File.WriteAllText(program, "");
            CollectionAssert.AreEqual(new[] { program }, InspectCommand.CreateStart(program: null, tool, "1.0.0", []).ArgumentList);
        }
        finally
        {
            source.Delete(recursive: true);
        }
    }
}
