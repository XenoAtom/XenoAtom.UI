// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace XenoAtom.UI.Generators.Tests;

/// <summary>Runs one analyzer on a small project.</summary>
internal static class AnalyzerTest
{
    /// <summary>Compiles sources without a problem and checks what the analyzer marks.</summary>
    /// <param name="analyzer">The analyzer.</param>
    /// <param name="source">The source. What must be reported is between <c>[|</c> and <c>|]</c>.</param>
    /// <returns>The messages.</returns>
    public static async Task<string[]> VerifyAsync(DiagnosticAnalyzer analyzer, string source)
    {
        source = $"using System.Collections.Generic; using System.Linq; using XenoAtom.Drawing; using XenoAtom.UI.Rendering;\n{source}";
        var project = new TestProject(source.Replace("[|", "", StringComparison.Ordinal).Replace("|]", "", StringComparison.Ordinal));
        project.Driver.RunGeneratorsAndUpdateCompilation(project.Compilation, out var output, out _);
        var errors = output.GetDiagnostics().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.AreEqual("", string.Join("\n", errors), "The source of the test does not compile.");

        var diagnostics = await output.WithAnalyzers([analyzer]).GetAnalyzerDiagnosticsAsync();
        var marked = output.SyntaxTrees.First().ToString();
        foreach (var span in diagnostics.Select(static diagnostic => diagnostic.Location.SourceSpan).OrderByDescending(static span => span.Start))
        {
            marked = marked.Insert(span.End, "|]").Insert(span.Start, "[|");
        }

        Assert.AreEqual(TestProject.Parse(source).ToString(), marked);
        Assert.IsTrue(diagnostics.All(static diagnostic => diagnostic is { Severity: DiagnosticSeverity.Warning, Descriptor.Category: "XenoAtom.UI" }));
        return [.. diagnostics.Select(static diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture))];
    }
}
