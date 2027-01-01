// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Tests;

/// <summary>A folder that a test has made itself under the temporary folder of the computer. No test touches a file anywhere else.</summary>
internal sealed class TempFolder : IDisposable
{
    private const string Start = "xaui-files-";

    public TempFolder() => Path = Directory.CreateTempSubdirectory(Start).FullName;

    /// <summary>Gets the full path.</summary>
    public string Path { get; }

    public string Get(string name) => System.IO.Path.Join(Path, name.Replace('/', System.IO.Path.DirectorySeparatorChar));

    /// <summary>Writes a file, and creates the folders around it.</summary>
    public string Write(string name, string text)
    {
        var path = Get(name);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    public void Dispose()
    {
        // Looked at once more before all in it goes: it is ours, and no link to something else.
        var folder = new DirectoryInfo(Path);
        var temp = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetTempPath());
        Assert.StartsWith(Start, folder.Name);
        Assert.AreEqual(temp, folder.Parent!.FullName);
        Assert.IsNull(folder.LinkTarget);
        if (folder.Exists)
        {
            // .NET takes away a link itself, and not what it leads to.
            folder.Delete(recursive: true);
        }
    }
}
