// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using XenoAtom.Reactive.Generators;
using XenoAtom.UI.Generators;

namespace XenoAtom.UI.Docs.Tests;

/// <summary>The files in <c>api/</c> have what others can use of each package. So nobody changes it without seeing it, and a review reads the files.</summary>
[TestClass]
public sealed class PublicApiTests
{
    private const string Command = "XAUI_API=write dotnet test XenoAtom.UI.Docs.Tests -c Release --filter PublicApi";

    private static readonly MetadataReference[] s_references =
        [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Select(static path => MetadataReference.CreateFromFile(path))];

    public static IEnumerable<string> Packages =>
        ["XenoAtom.UI", "XenoAtom.UI.AccessKit", "XenoAtom.UI.Mcp", "XenoAtom.UI.Mcp.Server", "XenoAtom.UI.Metal", "XenoAtom.UI.Sdl", "XenoAtom.UI.Testing", "XenoAtom.UI.Tint", "XenoAtom.UI.Vulkan"];

    [TestMethod]
    [DynamicData(nameof(Packages))]
    public void Package_HasTheApiOfItsFile(string package)
    {
        var path = $"api/{package}.txt";
        var actual = ApiWriter.Write(CSharpCompilation.Create("Api", references: s_references), package);
        if (Environment.GetEnvironmentVariable("XAUI_API") == "write")
        {
            File.WriteAllText(Path.Combine(Repository.Root, path), actual);
            return;
        }

        var expected = Repository.Exists(path) ? Repository.Read(path) : "";
        if (expected != actual)
        {
            Assert.Fail($"""
                The public API of {package} is not the one in {path}:

                {GetDifference(expected, actual)}

                When you want this change, write the file again in the folder src, and commit it with the code:

                    {Command}
                """);
        }
    }

    /// <summary>No package is without a file, and no file without a package.</summary>
    [TestMethod]
    public void EachPackage_HasAFile()
    {
        // A tool and a template have no API
        var libraries = from path in Repository.GetFiles("src", "*.csproj")
                        let project = Repository.Read(path)
                        where project.Contains("Library.props", StringComparison.Ordinal) && !project.Contains("<PackAsTool>", StringComparison.Ordinal) && !project.Contains("<PackageType>", StringComparison.Ordinal)
                        select Path.GetFileNameWithoutExtension(path);
        CollectionAssert.AreEquivalent(libraries.ToArray(), Packages.ToArray());
        CollectionAssert.AreEquivalent(Packages.Select(static package => $"api/{package}.txt").ToArray(), Repository.GetFiles("api", "*.txt").ToArray());
    }

    [TestMethod]
    public void Writer_IsShortAndLeavesNothingOut()
    {
        var actual = Write("""
            #nullable enable
            using System;
            using System.Threading;
            using System.Diagnostics.CodeAnalysis;
            using XenoAtom.Reactive;
            using XenoAtom.UI;
            using XenoAtom.UI.Input;

            namespace Letters;

            public partial class Paper : Visual
            {
                [Bindable] public partial string? Title { get; set; }
                [Bindable] public partial int Pages { get; private set; }
                [Bindable] public partial Action? Later { get; set; }
                [RoutedEvent] public partial event EventHandler<PaperEventArgs>? Folded;
                public event EventHandler? Lost;
                public const int Limit = 4;
                protected virtual void Fold(int times = 2, CancellationToken cancellationToken = default) { Lost?.Invoke(this, EventArgs.Empty); }
                public bool TryFold([NotNullWhen(true)] out string? how) { how = null; return false; }
                public T Get<T>(ReadOnlySpan<char> name) where T : class, IDisposable => null!;
                public override string ToString() => "";
                internal void Hidden() { }
            }

            public sealed class Card : Paper
            {
                [Obsolete("Use Title.")] public string Name { get; init; } = "";
            }

            public abstract class Tool { private protected Tool() { } protected void Hold() { } }
            public abstract class Pen : Tool { protected Pen() { } }
            public sealed class PaperEventArgs : RoutedEventArgs { internal PaperEventArgs() { } }
            public readonly record struct Size2(float Width, float Height = 1) { public float Area => Width * Height; }
            public abstract record Shape(string Name);
            public sealed record Letter(string Sender, string Recipient, string Subject, DateTimeOffset Sent, string? Answer = null, int Pages = 1) : IDisposable { public void Dispose() { } }
            [Flags] public enum Edges : byte { None, Left = 1, Right = 2, Both = 3 }
            public delegate ref readonly T Reader<in TKey, T>(TKey key) where T : struct;
            public static class PaperExtensions
            {
                public static TPaper Bold<TPaper>(this TPaper paper) where TPaper : Paper => paper;
                extension(Paper paper) { public bool IsThick => paper.Pages > 9; public Paper Cut(float at) => paper; }
            }
            """);
        Assert.AreEqual("""

            namespace Letters

            sealed class Card : Paper
              Card()
              [Obsolete("Use Title.")] string Name { get; init; }

            [Flags] enum Edges : byte { None, Left, Right, Both }

            sealed record Letter(
                string Sender,
                string Recipient,
                string Subject,
                DateTimeOffset Sent,
                string? Answer = null,
                int Pages = 1) : IDisposable
              void Dispose()

            class Paper : Visual
              Paper()
              const int Limit = 4
              [Bindable] Action? Later { get; set; }
              [Bindable] int Pages { get; }
              [Bindable] string? Title { get; set; }
              [RoutedEvent] event EventHandler<PaperEventArgs> Folded
              event EventHandler Lost
              protected virtual void Fold(int times = 2, CancellationToken cancellationToken = default)
              T Get<T>(ReadOnlySpan<char> name) where T : class, IDisposable
              bool TryFold([NotNullWhen(true)] out string? how)

            sealed class PaperEventArgs : RoutedEventArgs // only the library creates one

            static class PaperExtensions
              static TPaper Bold<TPaper>(this TPaper paper) where TPaper : Paper
              extension(Paper paper)
                bool IsThick { get; }
                Paper Cut(float at)

            abstract class Pen : Tool
              protected Pen()

            delegate ref readonly T Reader<in TKey, T>(TKey key) where T : struct

            abstract record Shape(string Name)

            readonly record struct Size2(float Width, float Height = 1)
              float Area { get; }

            abstract class Tool
              protected void Hold()

            // Types of other packages in this API
            //   XenoAtom.UI: RoutedEventArgs, Visual

            """.ReplaceLineEndings("\n"), actual[actual.IndexOf("\nnamespace", StringComparison.Ordinal)..]);
    }

    private static string Write(string source)
    {
        var options = CSharpParseOptions.Default;
        var compilation = CSharpCompilation.Create("Letters", [CSharpSyntaxTree.ParseText(source, options)], s_references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        CSharpGeneratorDriver.Create([new BindableGenerator().AsSourceGenerator(), new FluentGenerator().AsSourceGenerator(), new RoutedEventGenerator().AsSourceGenerator()], parseOptions: options)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        using var stream = new MemoryStream();
        var result = output.Emit(stream);
        Assert.IsTrue(result.Success, string.Join('\n', result.Diagnostics.Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));
        return ApiWriter.Write(CSharpCompilation.Create("Api", references: [.. s_references, MetadataReference.CreateFromImage(stream.ToArray())]), "Letters");
    }

    // The lines that only one of the two has, each below the type that it belongs to
    private static string GetDifference(string expected, string actual)
    {
        const int Limit = 60;
        var (before, after) = (GetLines(expected), GetLines(actual));
        var lines = before.Except(after).Select(static line => (line.Type, Text: $"- {line.Text}")).Concat(after.Except(before).Select(static line => (line.Type, Text: $"+ {line.Text}")))
            .GroupBy(static line => line.Type).SelectMany(static group => group.Select(static line => line.Text).Prepend($"  {group.Key}")).ToArray();
        return string.Join('\n', lines.Take(Limit)) + (lines.Length > Limit ? $"\n  … and {lines.Length - Limit} more lines" : "");

        static List<(string Type, string Text)> GetLines(string text)
        {
            var type = "";
            var lines = new List<(string, string)>();
            foreach (var line in text.Split('\n').Where(static line => line.Length > 0))
            {
                if (line[0] != ' ')
                {
                    type = line.Split(" : ")[0];
                }

                lines.Add((type, line));
            }

            return lines;
        }
    }
}
