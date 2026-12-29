// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Reflection;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class AssemblyTests
{
    [TestMethod]
    public void Library_DependsOnlyOnDotNetAndXenoAtom()
    {
        // The window system is pluggable, so SDL or another one must never become a dependency of the library itself.
        var assembly = Assembly.Load("XenoAtom.UI");
        foreach (var reference in assembly.GetReferencedAssemblies())
        {
            var name = reference.Name!;
            // The CI measures the coverage with coverlet, and the code it adds to the library refers to .NET as netstandard.
            Assert.IsTrue(name == "netstandard" || name.StartsWith("System.", StringComparison.Ordinal) || name.StartsWith("XenoAtom.", StringComparison.Ordinal), $"The library must not depend on {name}.");
        }
    }
}
