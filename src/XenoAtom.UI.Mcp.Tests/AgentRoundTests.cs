// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Mcp.Tests;

/// <summary>What the gestures of an agent do. The checks of real windows compare with the same files. <c>UPDATE_ROUND=1</c> writes them, and their diff is then to be read.</summary>
[TestClass]
public sealed class AgentRoundTests
{
    [TestMethod]
    [Timeout(120_000)]
    [DataRow(InputPace.Now)]
    [DataRow(InputPace.Fast)]
    [DataRow(InputPace.Person)]
    public void EachPaceDoesTheSame(string pace)
    {
        using var scope = new ToolScope(AgentRound.CreateWindow) { RunsClock = true };
        var text = scope.Wait(AgentRound.PlayAsync(scope.Client, pace)).ReplaceLineEndings("\n");

        // The picture of the app has no pointer of an agent.
        var picture = scope.App.Inspector.RenderAsync(new PictureRequest { Target = scope.App.Application.Windows[0].GetNodeRef() }) is var rendering && scope.Wait(rendering).Bitmap is { } bitmap ? bitmap : throw new AssertFailedException("There is no picture.");
        if (pace == InputPace.Now && Environment.GetEnvironmentVariable("UPDATE_ROUND") == "1")
        {
            File.WriteAllText(GetSource("Round.txt"), text);
            File.WriteAllBytes(GetSource("Round.png"), picture.Encode(new PngEncodeOptions()));
            return;
        }

        Assert.AreEqual(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Round.txt")).ReplaceLineEndings("\n"), text);
        var comparison = BitmapComparison.Compare(Bitmap.Load(Path.Combine(AppContext.BaseDirectory, "Round.png")), picture, tolerance: 4);
        Assert.IsTrue(comparison.IsEqual, comparison.ToString());
    }

    private static string GetSource(string name, [CallerFilePath] string path = "") => Path.Combine(Path.GetDirectoryName(path)!, name);
}
