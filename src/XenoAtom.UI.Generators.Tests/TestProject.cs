// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using XenoAtom.Reactive.Generators;

namespace XenoAtom.UI.Generators.Tests;

/// <summary>A small project in memory, compiled with the generator of the properties and the one of the fluent methods.</summary>
internal sealed class TestProject
{
    private const string SourcePath = "Source.cs";

    // The generated members need a documentation, and the sources of the tests do not.
    private const string MissingDocumentation = "CS1591";

    private static readonly CSharpParseOptions s_parseOptions = new(LanguageVersion.CSharp14, DocumentationMode.Diagnose);
    private static readonly ImmutableArray<MetadataReference> s_references = GetReferences();

    private readonly Compilation _output;

    public TestProject(string source, MetadataReference? library = null)
    {
        // A library and the project that uses it need names of their own.
        Compilation = CSharpCompilation.Create(
            library is null ? "Test" : "TestApp",
            [Parse(source)],
            library is null ? s_references : s_references.Add(library),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        Driver = CSharpGeneratorDriver
            .Create(
                [new BindableGenerator().AsSourceGenerator(), new FluentGenerator().AsSourceGenerator(), new VisitPropertiesGenerator().AsSourceGenerator(), new RoutedEventGenerator().AsSourceGenerator()],
                parseOptions: s_parseOptions,
                driverOptions: new GeneratorDriverOptions(default, trackIncrementalGeneratorSteps: true))
            .RunGeneratorsAndUpdateCompilation(Compilation, out _output, out _);
    }

    public CSharpCompilation Compilation { get; }

    public GeneratorDriver Driver { get; }

    /// <summary>Gets the files with fluent methods.</summary>
    public string[] Generated => [.. GetResult(Driver).GeneratedSources.Select(static source => source.SourceText.ToString())];

    public static GeneratorRunResult GetResult(GeneratorDriver driver)
        => driver.GetRunResult().Results.Single(static result => result.Generator.GetGeneratorType() == typeof(FluentGenerator));

    public static SyntaxTree Parse(string source)
        => CSharpSyntaxTree.ParseText($"using System; using XenoAtom.Reactive; using XenoAtom.UI; using XenoAtom.UI.Controls;\n{source}", s_parseOptions, path: SourcePath);

    /// <summary>Gets the errors and warnings of the compiler, such as <c>CS0121: text</c>.</summary>
    public string[] GetProblems() => [.. _output.GetDiagnostics()
        .Where(static diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
        .Where(static diagnostic => diagnostic.Id != MissingDocumentation || diagnostic.Location.SourceTree?.FilePath != SourcePath)
        .Select(static diagnostic => $"{diagnostic.Id}: {diagnostic.GetMessage(CultureInfo.InvariantCulture)}")];

    /// <summary>Compiles the project without any warning, for another project that uses it.</summary>
    public MetadataReference ToLibrary()
    {
        Assert.AreEqual("", string.Join("\n", GetProblems()), string.Join("\n", Generated));
        using var stream = new MemoryStream();
        Assert.IsTrue(_output.Emit(stream).Success);
        return MetadataReference.CreateFromImage(stream.ToArray());
    }

    /// <summary>Compiles the project without any warning, and calls the method <c>static string Run()</c> of its class <c>Program</c>.</summary>
    public string Run()
    {
        Assert.AreEqual("", string.Join("\n", GetProblems()), string.Join("\n", Generated));
        using var stream = new MemoryStream();
        var result = _output.Emit(stream);
        Assert.IsTrue(result.Success, string.Join("\n", result.Diagnostics));
        stream.Position = 0;
        var context = new AssemblyLoadContext(name: null, isCollectible: true);
        try
        {
            var program = context.LoadFromStream(stream).GetType("Program", throwOnError: true)!;
            return (string)program.GetMethod("Run", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, BindingFlags.DoNotWrapExceptions, null, null, null)!;
        }
        finally
        {
            context.Unload();
        }
    }

    private static ImmutableArray<MetadataReference> GetReferences()
    {
        // The libraries are among the assemblies of this process.
        var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        return [.. paths
            .Where(static path => Path.GetFileName(path) is var name
                && (name.StartsWith("System.", StringComparison.Ordinal) || name.StartsWith("XenoAtom.Drawing", StringComparison.Ordinal) || name is "netstandard.dll" or "XenoAtom.Reactive.dll" or "XenoAtom.UI.dll"))
            .Select(static path => MetadataReference.CreateFromFile(path))];
    }
}
