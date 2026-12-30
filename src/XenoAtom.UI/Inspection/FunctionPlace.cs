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

    /// <summary>Gets such as <c>function in MainWindow.cs:42</c>.</summary>
    public static string Describe(Delegate function)
        => $"function in {(RuntimeFeature.IsDynamicCodeSupported ? Find(function) : null) ?? GetName(function)}";

    private static string GetName(Delegate function)
        => DiagnosticMethodInfo.Create(function) is { } method ? $"{method.DeclaringTypeName}.{method.Name}" : "the app";

    private static string? Find(Delegate function)
    {
        var method = function.Method;
        return s_places.GetOrAdd((method.Module, method.MetadataToken), static key => Read(key.Module, key.Token));
    }

    [UnconditionalSuppressMessage("SingleFile", "IL3000", Justification = "In a single file the location is empty, and then the name of the method is told.")]
    private static string? Read(System.Reflection.Module module, int token)
    {
        try
        {
            var path = module.Assembly.Location;
            if (path.Length == 0)
            {
                return null;
            }

            using var file = File.OpenRead(path);
            using var assembly = new PEReader(file);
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
