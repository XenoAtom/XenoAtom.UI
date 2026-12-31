// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;

namespace XenoAtom.UI.Inspection;

/// <summary>
/// Tells where a function is in the code. The names that the compiler gives to a lambda help nobody, so it looks into the debug information of the assembly.
/// </summary>
/// <remarks>
/// The debug information is there while a developer works. A native app has none, and gets the name of the method. This way no app contains file names or texts
/// of its functions, as it would with attributes such as <see cref="CallerFilePathAttribute"/>.
/// </remarks>
internal static class FunctionPlace
{
    private static readonly ConcurrentDictionary<(System.Reflection.Module Module, int Token), string?> s_places = new();

    /// <summary>
    /// Gets whether the assembly can have debug information beside it. The trimmer makes it <see langword="false"/>, so a published program does not have the code that
    /// reads it. <see cref="RuntimeFeature.IsDynamicCodeSupported"/> does not tell this: with <c>PublishAot</c> in the project it is off in each build.
    /// </summary>
    [FeatureGuard(typeof(RequiresUnreferencedCodeAttribute))]
    [UnconditionalSuppressMessage("Trimming", "IL4000", Justification = "Without the trimmer it is true, and nothing is missing then.")]
    private static bool CanHaveDebugInformation => true;

    /// <summary>Gets such as <c>function in MainWindow.cs:42</c>.</summary>
    public static string Describe(Delegate function)
        => $"function in {(CanHaveDebugInformation ? Find(function) : null) ?? GetName(function)}";

    private static string GetName(Delegate function)
        => DiagnosticMethodInfo.Create(function) is { } method ? $"{method.DeclaringTypeName}.{method.Name}" : "the app";

    private static string? Find(Delegate function)
    {
        var method = function.Method;
        return s_places.GetOrAdd((method.Module, method.MetadataToken), static key => Read(key.Module, key.Token));
    }

    [UnconditionalSuppressMessage("SingleFile", "IL3000", Justification = "In a single file the location is empty, and then the name of the method is told.")]
    private static string? Read(System.Reflection.Module module, int token)
        => module.Assembly.Location is { Length: > 0 } path ? Read(path, module.ModuleVersionId, token) : null;

    /// <summary>Gets the place of a method, or <see langword="null"/> when the file has none, or is from another build than the module that runs.</summary>
    internal static string? Read(string path, Guid moduleVersionId, int token)
    {
        try
        {
            using var file = File.OpenRead(path);
            using var assembly = new PEReader(file);

            // Somebody can build again while the app runs. In the new file the same token is another method.
            var metadata = assembly.GetMetadataReader();
            if (metadata.GetGuid(metadata.GetModuleDefinition().Mvid) != moduleVersionId)
            {
                return null;
            }

            if (!assembly.TryOpenAssociatedPortablePdb(path, static pdb => File.Exists(pdb) ? File.OpenRead(pdb) : null, out var provider, out _) || provider is null)
            {
                return null;
            }

            using (provider)
            {
                var reader = provider.GetMetadataReader();
                var handle = MetadataTokens.MethodDefinitionHandle(token & 0xFFFFFF);
                foreach (var point in reader.GetMethodDebugInformation(handle).GetSequencePoints())
                {
                    if (!point.IsHidden)
                    {
                        // The place where the project was compiled can have other separators.
                        var name = reader.GetString(reader.GetDocument(point.Document).Name);
                        return FormattableString.Invariant($"{name[(name.LastIndexOfAny(['/', '\\']) + 1)..]}:{point.StartLine}");
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or BadImageFormatException or ArgumentException or InvalidOperationException)
        {
            // Without debug information, or with one that belongs to another build.
        }

        return null;
    }
}
