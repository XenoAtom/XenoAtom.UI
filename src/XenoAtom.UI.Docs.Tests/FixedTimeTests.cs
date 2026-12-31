// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.RegularExpressions;

namespace XenoAtom.UI.Docs.Tests;

/// <summary>What a control does by itself takes a time of <see cref="MotionSettings"/>, so an app changes all of them at one place. A time in the code of a control or a renderer would stay as it is.</summary>
[TestClass]
public sealed partial class FixedTimeTests
{
    /// <summary>What says something that no hand has done: it repeats, or follows a value of the machine. <see cref="MotionSettings"/> has only a speed for it.</summary>
    private static readonly string[] s_allowed =
    [
        "Controls/Spinner.cs",          // How long it waits until it is shown
        "LiveHistory.cs",               // How many points a curve keeps
        "Motions/Motion.cs",
        "Motions/MotionSettings.cs",
        "Motions/Scroller.cs",          // What a finger has pulled beyond an end comes back
        "Rendering/BlockProgressLook.cs",
        "Rendering/CaretShape.cs",      // It blinks as the system says
        "Rendering/DialShape.cs",       // The dot of a live value
        "Rendering/GaugeShape.cs",
        "Rendering/MeterShape.cs",
        "Rendering/ProgressBarLook.cs",
        "Rendering/ProgressShape.cs",
        "Rendering/RingProgressLook.cs",
        "Rendering/ScopeShape.cs",
    ];

    [TestMethod]
    public void NoControl_HasATimeOfItsOwn()
    {
        const string Folder = "src/XenoAtom.UI/";
        var found = Repository.GetFiles("src/XenoAtom.UI", "*.cs")
            .Where(static path => !path.Contains("/obj/", StringComparison.Ordinal) && !path.Contains("/bin/", StringComparison.Ordinal))
            .Where(static path => HasFixedTime(Repository.Read(path)))
            .Select(static path => path[Folder.Length..])
            .ToArray();
        Assert.IsEmpty(found.Except(s_allowed), "Take a time of ControlMotions, such as Glide. A new kind of motion is a new purpose in MotionSettings.");
        Assert.IsEmpty(s_allowed.Except(found), "This file has no fixed time any more, so take it out of the list.");
    }

    [TestMethod]
    [DataRow("context.Moving(1, place, Motion.Sixteenth)", true)]
    [DataRow("Way => new(3 * Motion.Quarter.Duration)", true)]
    [DataRow("new Motion(time)", true)]
    [DataRow("Motion Way = new(TimeSpan.Zero);", true)]
    [DataRow("    /// <see cref=\"Motion.Eighth\"/>", false)]
    [DataRow("Go(place); // Motion.Eighth", false)]
    [DataRow("ControlMotions.Glide", false)]
    [DataRow("var motion = Motion.None;", false)]
    public void AFixedTime_IsFound(string code, bool isFixed) => Assert.AreEqual(isFixed, HasFixedTime(code));

    private static bool HasFixedTime(string code) => FixedTime.IsMatch(Comment.Replace(code, ""));

    [GeneratedRegex(@"\bMotion\.(Grace|Sixteenth|DottedSixteenth|Eighth|Quarter)\b|\bnew Motion\(|\bMotion \w+ (=|=>) new\(")]
    private static partial Regex FixedTime { get; }

    [GeneratedRegex("//.*")]
    private static partial Regex Comment { get; }
}
