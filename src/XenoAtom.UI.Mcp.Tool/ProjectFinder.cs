// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Xml;
using System.Xml.Linq;
using XenoAtom.UI.Mcp.Server;

namespace XenoAtom.UI.Mcp.Tool;

/// <summary>Finds the projects of apps below a folder. It only reads the project files, and runs nothing of them.</summary>
internal static class ProjectFinder
{
    private const int MaxDepth = 6;
    private const int MaxFolders = 3000;
    private const int MaxProjects = 20;

    private static readonly string[] s_testPackages = ["MSTest", "Microsoft.NET.Test.Sdk", "xunit", "NUnit", "TUnit"];

    private static readonly EnumerationOptions s_options = new() { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint };

    public static IReadOnlyList<StartableProject> Find(string root, CancellationToken cancellationToken)
    {
        var projects = new List<StartableProject>();
        var folders = new Queue<(string Path, int Depth)>([(root, 0)]);

        // The near folders come first, so the limits leave out what is far away.
        for (var count = 0; count < MaxFolders && projects.Count < MaxProjects && folders.TryDequeue(out var folder); count++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                foreach (var file in Directory.EnumerateFiles(folder.Path, "*.csproj", s_options).Order(StringComparer.Ordinal))
                {
                    if (Read(root, file) is { } project)
                    {
                        projects.Add(project);
                    }
                }

                if (folder.Depth < MaxDepth)
                {
                    foreach (var path in Directory.EnumerateDirectories(folder.Path, "*", s_options).Order(StringComparer.Ordinal))
                    {
                        if (Path.GetFileName(path) is not ("bin" or "obj" or "node_modules" or "artifacts"))
                        {
                            folders.Enqueue((path, folder.Depth + 1));
                        }
                    }
                }
            }
            catch (IOException)
            {
                // The folder has gone meanwhile.
            }
        }

        // What can be seen comes first.
        return [.. projects.OrderByDescending(static project => project.HasEndpoint).Take(MaxProjects)];
    }

    /// <summary>
    /// Reads a project with the file that MSBuild reads before it. A library, a tool, a test and a program without XenoAtom.UI are no apps. A condition counts as met:
    /// many projects have the endpoint only in Debug, which is what "dotnet run" builds.
    /// </summary>
    private static StartableProject? Read(string root, string file)
    {
        if (Load(file) is not { } elements)
        {
            return null;
        }

        for (var folder = Path.GetDirectoryName(file); folder is not null; folder = Path.GetDirectoryName(folder))
        {
            var shared = Path.Combine(folder, "Directory.Build.props");
            if (File.Exists(shared))
            {
                elements = [.. Load(shared) ?? [], .. elements];
                break;
            }

            if (folder == root)
            {
                break;
            }
        }

        if (!Has("OutputType", "Exe", "WinExe") || Has("PackAsTool", "true") || Has("IsTestProject", "true"))
        {
            return null;
        }

        var references = elements
            .Where(static element => element.Name.LocalName is "PackageReference" or "ProjectReference")
            .Select(static element => (string?)element.Attribute("Include") ?? "")
            .Select(static reference => reference.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ? Path.GetFileNameWithoutExtension(reference.Replace('\\', '/')) : reference)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (references.Any(static name => s_testPackages.Any(package => name.StartsWith(package, StringComparison.OrdinalIgnoreCase))))
        {
            return null;
        }

        var hasEndpoint = references.Contains("XenoAtom.UI.Mcp");
        return hasEndpoint || references.Any(static name => name.Equals("XenoAtom.UI", StringComparison.OrdinalIgnoreCase) || name.StartsWith("XenoAtom.UI.", StringComparison.OrdinalIgnoreCase))
            ? new StartableProject(file, hasEndpoint)
            : null;

        // The last one counts, as in MSBuild.
        bool Has(string name, params ReadOnlySpan<string> values)
            => elements.LastOrDefault(element => element.Name.LocalName == name) is { } element && values.Contains(element.Value.Trim(), StringComparer.OrdinalIgnoreCase);
    }

    private static XElement[]? Load(string file)
    {
        try
        {
            return [.. XDocument.Load(file).Descendants()];
        }
        catch (Exception exception) when (exception is XmlException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
