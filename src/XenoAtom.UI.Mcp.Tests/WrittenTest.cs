// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.ExceptionServices;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>Compiles the code that ui_test has written, as a project of somebody else does, and runs it.</summary>
internal static class WrittenTest
{
    private static readonly MetadataReference[] s_references =
        [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Select(static path => MetadataReference.CreateFromFile(path))];

    public static string GetCode(string answer)
    {
        const string Start = "```csharp\n";
        var start = answer.IndexOf(Start, StringComparison.Ordinal) + Start.Length;
        return answer[start..answer.LastIndexOf("```", StringComparison.Ordinal)];
    }

    /// <summary>Runs the test. What it throws comes out.</summary>
    public static void Run(string code, string name)
    {
        var compilation = CSharpCompilation.Create(
            // One process keeps each assembly, and several tests can write the same name.
            $"{name}-{Guid.NewGuid():N}",
            [CSharpSyntaxTree.ParseText(code)],
            s_references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        var problems = result.Diagnostics.Where(static diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning).ToArray();
        Assert.IsEmpty(problems, $"{string.Join("\n", problems.Select(static problem => problem.ToString()))}\n{code}");
        stream.Position = 0;

        // The types of the test and of what it uses are those of this test.
        var type = AssemblyLoadContext.Default.LoadFromStream(stream).GetType(name + "Tests")!;
        Exception? failure = null;

        // A thread runs one app at a time, and this one can have the app of the agent.
        var thread = new Thread(() =>
        {
            try
            {
                type.GetMethod(name)!.CreateDelegate<Action>(Activator.CreateInstance(type)).Invoke();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.Start();
        thread.Join();
        if (failure is not null)
        {
            ExceptionDispatchInfo.Throw(failure);
        }
    }
}
