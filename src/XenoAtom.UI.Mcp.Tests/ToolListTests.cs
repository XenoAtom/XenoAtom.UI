// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>An agent chooses by these texts, so a change of one is seen in a review.</summary>
[TestClass]
public class ToolListTests
{
    private static readonly JsonSerializerOptions s_options = new() { WriteIndented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [TestMethod]
    public void TheToolsAreThoseOfTheFile()
    {
        var text = new StringBuilder();
        foreach (var tool in ToolServer.Tools)
        {
            text.Append("# ").Append(tool.Name).Append(tool.Annotations!.ReadOnlyHint == true ? " (reads)" : " (changes)").Append('\n');
            text.Append(tool.Description).Append('\n');
            text.Append(JsonSerializer.Serialize(tool.InputSchema, s_options)).Append("\n\n");
        }

        // With this variable the test writes the file.
        var path = GetPath();
        if (Environment.GetEnvironmentVariable("UPDATE_TOOLS") == "1")
        {
            File.WriteAllText(path, text.ToString());
        }

        var expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Tools.txt")).ReplaceLineEndings("\n");
        Assert.AreEqual(expected, text.ToString(), $"The tools have changed. Run this test with UPDATE_TOOLS=1, build again, and read the change of {path}.");
    }

    private static string GetPath([CallerFilePath] string path = "") => Path.Combine(Path.GetDirectoryName(path)!, "Tools.txt");
}
