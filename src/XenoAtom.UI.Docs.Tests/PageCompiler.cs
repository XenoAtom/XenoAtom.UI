// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

// Its types have the names of some of System.Text.Json.
extern alias JsonGenerator;

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using JsonGenerator::System.Text.Json.SourceGeneration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using XenoAtom.Reactive.Generators;
using XenoAtom.UI.Generators;

namespace XenoAtom.UI.Docs.Tests;

/// <summary>Compiles the C# of all pages at once, as an app that has the packages: with their generators and their analyzers.</summary>
internal static class PageCompiler
{
    // What the project of a reader has without a line of code
    private const string GlobalUsings = """
        global using System;
        global using System.Collections.Generic;
        global using System.IO;
        global using System.Linq;
        global using System.Net.Http;
        global using System.Threading;
        global using System.Threading.Tasks;
        global using XenoAtom.Reactive;
        """;

    // The place of what is around the code of a page. With "#line hidden" the analyzers would take all of it for generated code.
    private const string Around = "around.cs";

    // An example can end before it uses everything, and not each one waits for something
    private static readonly string[] s_unused = ["CS0067", "CS0168", "CS0169", "CS0219", "CS0414", "CS0649", "CS1998", "CS8321"];

    // The preprocessor sees a Debug build, because the tools for it are in the docs
    private static readonly CSharpParseOptions s_parseOptions = CSharpParseOptions.Default.WithPreprocessorSymbols("DEBUG");

    private static readonly MetadataReference[] s_references =
        [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Select(static path => MetadataReference.CreateFromFile(path))];

    // The program that takes the pictures of the website has no framework for tests
    private static readonly string[] s_tests = Type.GetType("Microsoft.VisualStudio.TestTools.UnitTesting.TestMethodAttribute, MSTest.TestFramework") is { Namespace: { } name } ? [name] : [];

    /// <summary>Gets the types that a reader can use.</summary>
    public static ILookup<string, Type> Types { get; } = GetTypes();

    // A block without usings sees all namespaces of the library: an editor finds them. Few apps need the one for text of XenoAtom.Drawing, and it has names that are here too.
    private static readonly string s_usings = string.Join(' ', Types.SelectMany(static types => types).Select(static type => type.Namespace).Where(static name => name is not null and not "XenoAtom.Drawing.Text").Distinct()
        .Append("System.Globalization").Concat(s_tests).Order(StringComparer.Ordinal).Select(static name => $"using {name};"));

    /// <summary>Compiles pages, and returns what is wrong, such as <c>doc/a.md:12: CS0103: text</c>.</summary>
    public static Task<string[]> CompileAsync(IEnumerable<DocPage> pages) => CompileAsync(pages, Stream.Null, see: null);

    /// <summary>Compiles pages into an assembly, for the program that takes the pictures of the website. The block 2 of the first page is the method <c>Run</c> of <c>Docs.Page0.Block2</c>.</summary>
    /// <param name="pages">The pages.</param>
    /// <param name="assembly">Gets the assembly.</param>
    /// <param name="see">A public method that each block calls with the objects that it creates, or <see langword="null"/>.</param>
    public static async Task<string[]> CompileAsync(IEnumerable<DocPage> pages, Stream assembly, string? see)
    {
        var problems = new List<(string Path, int Line, string Text)>();
        var trees = new List<SyntaxTree> { CSharpSyntaxTree.ParseText(GlobalUsings, s_parseOptions, "usings.cs") };
        var wrong = new Dictionary<(string Path, int Line), string>();
        var given = new List<SyntaxTree>();
        var scopes = pages.Index().ToDictionary(static page => page.Item, static page => $"Docs.Page{page.Index}");
        foreach (var (page, scope) in scopes)
        {
            var shared = page.Shared is null ? null : scopes[page.Shared];
            if (page.Given.Count > 0)
            {
                given.Add(Parse(GetGiven(page, scope, shared)));
            }

            foreach (var (number, block) in page.Blocks.Index())
            {
                if (block.Language != "csharp" || block.Marks.ContainsKey("file") || (s_tests.Length == 0 && block.Code.Text.Contains("[TestMethod]", StringComparison.Ordinal)))
                {
                    continue;
                }

                if (block.Marks.TryGetValue("wrong", out var id))
                {
                    if (!block.Code.Text.Contains("// wrong", StringComparison.Ordinal))
                    {
                        problems.Add((page.Path, block.Code.Line, $"no line with '// wrong' for {id}"));
                    }

                    foreach (var (offset, _) in block.Code.Text.Split('\n').Index().Where(static line => line.Item.Contains("// wrong", StringComparison.Ordinal)))
                    {
                        wrong.Add((page.Path, block.Code.Line + offset), id);
                    }
                }

                // What is no C# would shift the errors of the code around it
                var errors = GetSyntaxErrors(block.Code.Text).ToArray();
                problems.AddRange(errors.Select(error => (page.Path, block.Code.Line + error.Location.GetLineSpan().StartLinePosition.Line, $"{error.Id}: {error.GetMessage(CultureInfo.InvariantCulture)}")));
                if (errors.Length == 0)
                {
                    trees.Add(Parse(GetBlock(page, block, scope, shared, $"Block{number}", see)));
                }
            }
        }

        var compilation = CSharpCompilation.Create("Docs", [.. trees, .. given], s_references, new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            nullableContextOptions: NullableContextOptions.Enable,
            specificDiagnosticOptions: s_unused.Select(static id => KeyValuePair.Create(id, ReportDiagnostic.Suppress))));
        CSharpGeneratorDriver
            .Create([new BindableGenerator().AsSourceGenerator(), new JsonSourceGenerator().AsSourceGenerator(), .. Create<IIncrementalGenerator>().Select(static generator => generator.AsSourceGenerator())], parseOptions: s_parseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var generated);
        var diagnostics = await output.WithAnalyzers([.. Create<DiagnosticAnalyzer>(), .. Create<DiagnosticAnalyzer>(typeof(BindableGenerator))]).GetAllDiagnosticsAsync();

        // Some errors come only when the program is written, such as a span that is used after an await.
        var written = output.Emit(assembly).Diagnostics;
        foreach (var diagnostic in diagnostics.Concat(generated).Concat(written).Where(static diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning).Distinct())
        {
            var place = diagnostic.Location.GetMappedLineSpan();
            var line = place.StartLinePosition.Line + 1;
            if (!wrong.Remove((place.Path, line), out var expected) || expected != diagnostic.Id)
            {
                problems.Add((place.Path, line, $"{diagnostic.Id}: {diagnostic.GetMessage(CultureInfo.InvariantCulture)}"));
            }
        }

        problems.AddRange(wrong.Select(static line => (line.Key.Path, line.Key.Line, $"nothing reports {line.Value}")));
        problems.AddRange(GetUnusedGiven(output, given));
        return [.. problems.Distinct().OrderBy(static problem => problem.Path, StringComparer.Ordinal).ThenBy(static problem => problem.Line).Select(static problem => $"{problem.Path}:{problem.Line}: {problem.Text}")];
    }

    /// <summary>Compiles one file as an app that has nothing else, and returns its errors.</summary>
    public static string[] CompileAlone(string path)
    {
        var compilation = CSharpCompilation.Create("Alone", [Parse(GlobalUsings), CSharpSyntaxTree.ParseText(Repository.Read(path), s_parseOptions, path)], s_references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        CSharpGeneratorDriver
            .Create([new BindableGenerator().AsSourceGenerator(), .. Create<IIncrementalGenerator>().Select(static generator => generator.AsSourceGenerator())], parseOptions: s_parseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        return [.. from diagnostic in output.GetDiagnostics()
                   where diagnostic.Severity == DiagnosticSeverity.Error
                   select $"{path}:{diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1}: {diagnostic.Id}: {diagnostic.GetMessage(CultureInfo.InvariantCulture)}"];
    }

    private static SyntaxTree Parse(string source) => CSharpSyntaxTree.ParseText(source, s_parseOptions);

    /// <summary>Puts what a page needs beside its blocks: types into the namespace of the page, all else into a class whose members each block can use.</summary>
    private static string GetGiven(DocPage page, string scope, string? shared)
    {
        StringBuilder types = new(), members = new();
        foreach (var code in page.Given)
        {
            var tree = CSharpSyntaxTree.ParseText(code.Text, s_parseOptions);
            foreach (var member in tree.GetCompilationUnitRoot().Members)
            {
                var isType = member is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax;
                var line = code.Line + tree.GetLineSpan(member.Span).StartLinePosition.Line;
                (isType ? types : members).Append(CultureInfo.InvariantCulture, $"\n#line {line} \"{page.Path}\"\n{(isType ? "" : "internal static ")}{member}");
            }
        }

        return $"{s_usings}\n{GetHead(scope, shared)} using static Given;{types}\n#line 1 \"{Around}\"\ninternal static class Given {{ {members}\n#line 1 \"{Around}\"\n}} }} }}";
    }

    // The names of the shared page hide those of the library, and the page and its blocks hide both
    private static string GetHead(string scope, string? shared)
        => $"namespace Docs {{ {(shared is null ? "" : $"using {shared}; using static {shared}.Given;")} namespace {scope["Docs.".Length..]} {{";

    /// <summary>Puts the statements of a block into a method, its members beside this method, and its types beside the class.</summary>
    private static string GetBlock(DocPage page, PageBlock block, string scope, string? shared, string name, string? see)
    {
        var (path, code) = (page.Path, block.Code);
        var isAlone = block.Marks.ContainsKey("wrong") || (shared is not null && block.Marks.ContainsKey("in")); // All examples of a source file have the same class around them
        var tree = CSharpSyntaxTree.ParseText(code.Text, s_parseOptions);
        var root = tree.GetCompilationUnitRoot();
        StringBuilder types = new(), members = new(), statements = new();
        if (root.Usings.Count == 0 && IsExpression(code.Text))
        {
            statements.Append(CultureInfo.InvariantCulture, $"\n#line {code.Line} \"{path}\"\n{(see is null ? "_ = " : $"{see}(")}{code.Text}\n{(see is null ? "" : ")")};");
        }
        else
        {
            // A whole file can have a namespace. Here the one of the page takes its place, so that the other blocks find its types.
            foreach (var member in root.Members is [FileScopedNamespaceDeclarationSyntax file] ? file.Members : root.Members)
            {
                var target = member switch
                {
                    GlobalStatementSyntax { Statement: LocalFunctionStatementSyntax { Modifiers: [var first, ..] } } when IsAccess(first) => members,
                    GlobalStatementSyntax => statements,
                    BaseTypeDeclarationSyntax or DelegateDeclarationSyntax => types,
                    _ => members,
                };
                var text = member.ToFullString();
                if (see is not null && member is GlobalStatementSyntax { Statement: ExpressionStatementSyntax { Expression: BaseObjectCreationExpressionSyntax or InvocationExpressionSyntax } created } && created.ToString().StartsWith("new ", StringComparison.Ordinal))
                {
                    text = $"{see}({created.Expression.ToFullString()});";
                }

                target.Append(CultureInfo.InvariantCulture, $"\n#line {code.Line + tree.GetLineSpan(member.FullSpan).StartLinePosition.Line} \"{path}\"\n{text}");
                if (see is not null && member is GlobalStatementSyntax { Statement: LocalDeclarationStatementSyntax local })
                {
                    statements.Append(string.Concat(local.Declaration.Variables.Select(variable => $"\n{see}({variable.Identifier.Text});")));
                }
            }

            // An #endif belongs to the end of the text
            statements.Append(root.EndOfFileToken.LeadingTrivia.ToFullString());
        }

        // A block with usings has only these, as in the file of a reader
        var usings = root.Usings.Count > 0 ? string.Concat(root.Usings.Select(line => $"\n#line {code.Line + tree.GetLineSpan(line.Span).StartLinePosition.Line} \"{path}\"\n{line}")) : s_usings;
        var (declaration, close) = block.Marks.TryGetValue("in", out var around) ? (around, "") : ($"static class {name}", "");
        if (declaration.Contains('{', StringComparison.Ordinal))
        {
            close = "}"; // It names the method too, as in: class A : B { void Render(DrawContext context)
        }
        else if (statements.Length > 0)
        {
            statements.Insert(0, $"private {(around is null ? "static " : "")}async global::System.Threading.Tasks.Task Run() {{").Append(CultureInfo.InvariantCulture, $"\n#line 1 \"{Around}\"\n}}");
        }

        return $$"""
            {{usings}}
            #line 1 "{{Around}}"
            {{GetHead(scope + (isAlone ? "." + name : ""), shared)}}
            {{(page.Given.Count > 0 ? $"using static {scope}.Given;" : "")}}
            {{types}}
            #line {{code.Line}} "{{path}}"
            {{declaration}}
            {
            {{members}}
            {{statements}}
            #line 1 "{{Around}}"
            }{{close}}
            } }
            """;
    }

    // A page can show a type before the statements that use it (CS8803), and a method with an access (CS0106)
    private static IEnumerable<Diagnostic> GetSyntaxErrors(string text)
        => IsExpression(text) ? [] : CSharpSyntaxTree.ParseText(text, s_parseOptions).GetDiagnostics().Where(static error => error.Id is not ("CS8803" or "CS0106"));

    private static bool IsAccess(SyntaxToken modifier) => modifier.Kind() is SyntaxKind.PublicKeyword or SyntaxKind.ProtectedKeyword or SyntaxKind.PrivateKeyword or SyntaxKind.InternalKeyword;

    private static bool IsExpression(string text)
    {
        var expression = SyntaxFactory.ParseExpression(text, consumeFullText: true);
        return !expression.ContainsDiagnostics && expression.Span.Length > 0;
    }

    /// <summary>Finds what a page gives and no block uses, so that it goes when the code changes.</summary>
    private static IEnumerable<(string Path, int Line, string Text)> GetUnusedGiven(Compilation compilation, List<SyntaxTree> given)
    {
        var used = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var tree in compilation.SyntaxTrees)
        {
            var model = compilation.GetSemanticModel(tree);
            foreach (var name in tree.GetRoot().DescendantNodes().OfType<SimpleNameSyntax>())
            {
                if (model.GetSymbolInfo(name) is var info && (info.Symbol ?? info.CandidateSymbols.FirstOrDefault()) is { } symbol)
                {
                    used.Add((symbol as IMethodSymbol)?.ReducedFrom ?? symbol.OriginalDefinition);
                    if (symbol is IMethodSymbol { MethodKind: MethodKind.Constructor })
                    {
                        used.Add(symbol.ContainingType.OriginalDefinition);
                    }
                }
            }
        }

        return from tree in given
               let model = compilation.GetSemanticModel(tree)
               from member in tree.GetRoot().DescendantNodes().OfType<MemberDeclarationSyntax>()
               where member is not BaseNamespaceDeclarationSyntax
                   && (member.Parent is BaseNamespaceDeclarationSyntax && member is not ClassDeclarationSyntax { Identifier.Text: "Given" } || member.Parent is ClassDeclarationSyntax { Identifier.Text: "Given" })
               from symbol in member is FieldDeclarationSyntax field ? field.Declaration.Variables.Select(variable => model.GetDeclaredSymbol(variable)) : [model.GetDeclaredSymbol(member)]
               where symbol is not null && !used.Contains(symbol)
               let place = tree.GetMappedLineSpan(member.Span)
               select (place.Path, place.StartLinePosition.Line + 1, $"no block uses '{symbol.Name}'");
    }

    private static IEnumerable<T> Create<T>(Type? neighbor = null)
        => (neighbor ?? typeof(FluentGenerator)).Assembly.GetTypes().Where(static type => !type.IsAbstract && type.IsAssignableTo(typeof(T))).Select(static type => (T)Activator.CreateInstance(type)!);

    private static ILookup<string, Type> GetTypes()
    {
        string[] libraries = ["XenoAtom.Drawing", "XenoAtom.Drawing.Primitives", "XenoAtom.Drawing.Svg", "XenoAtom.Drawing.Text", "XenoAtom.Reactive",
            "XenoAtom.UI", "XenoAtom.UI.AccessKit", "XenoAtom.UI.Mcp", "XenoAtom.UI.Metal", "XenoAtom.UI.Sdl", "XenoAtom.UI.Testing", "XenoAtom.UI.Tint", "XenoAtom.UI.Vulkan"];
        return libraries.SelectMany(static name => System.Reflection.Assembly.Load(name).GetExportedTypes()).ToLookup(static type => type.Name.Split('`')[0]);
    }
}
