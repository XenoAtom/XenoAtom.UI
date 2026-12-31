// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using XenoAtom.UI.Controls;
using Group = System.Text.RegularExpressions.Group;

namespace Editor.Model;

/// <summary>Something that a build or a test has found.</summary>
/// <param name="Path">The file, or <see langword="null"/> when it is about no file.</param>
/// <param name="Line">The line, from 1 on, or 0.</param>
/// <param name="Column">The column, from 1 on, or 0.</param>
/// <param name="Text">What is wrong.</param>
/// <param name="Code">Its number, such as CS0103, or the name of the test.</param>
/// <param name="IsWarning">Whether the result is there all the same.</param>
public sealed record RunProblem(string? Path, int Line, int Column, string Text, string? Code, bool IsWarning);

/// <summary>Reads what <c>dotnet build</c> and <c>dotnet test</c> write, one line after the other.</summary>
/// <param name="folder">The folder in which they run.</param>
public sealed partial class DotNetReader(string folder)
{
    // No message is so long, and a line with a whole file in it is not searched.
    private const int LongestLine = 8 * 1024;

    // A build says each problem twice: when it comes, and at its end.
    private readonly HashSet<RunProblem> _found = [];

    // A test that has failed, until the line of the code is there.
    private string? _test;
    private string? _message;

    /// <summary>Gets how many tests were right.</summary>
    public int Passed { get; private set; }

    /// <summary>Gets how many tests were not.</summary>
    public int Failed { get; private set; }

    /// <summary>Gets how many tests nobody has run.</summary>
    public int Skipped { get; private set; }

    /// <summary>Reads a line.</summary>
    /// <param name="line">The line.</param>
    /// <param name="problem">What was found with it, or <see langword="null"/>.</param>
    /// <returns>How much the line matters.</returns>
    public LogSeverity Read(string line, out RunProblem? problem)
    {
        ArgumentNullException.ThrowIfNull(line);
        problem = null;
        if (line.Length > LongestLine)
        {
            return LogSeverity.Info;
        }

        if (Message().Match(line) is { Success: true } message)
        {
            problem = Take(new RunProblem(
                message.Groups["file"] is { Success: true } file ? GetPath(file.Value) : null,
                GetNumber(message.Groups["line"]),
                GetNumber(message.Groups["column"]),
                message.Groups["text"].Value,
                message.Groups["code"] is { Success: true } code ? code.Value : null,
                message.Groups["kind"].Value == "warning"));
            return message.Groups["kind"].Value == "warning" ? LogSeverity.Warning : LogSeverity.Error;
        }

        if (Summary().Match(line) is { Success: true } summary)
        {
            // There is one for each project.
            Failed += GetNumber(summary.Groups["failed"]);
            Passed += GetNumber(summary.Groups["passed"]);
            Skipped += GetNumber(summary.Groups["skipped"]);
            problem = End();
            return line.StartsWith("Failed", StringComparison.Ordinal) ? LogSeverity.Error : LogSeverity.Info;
        }

        if (FailedTest().Match(line) is { Success: true } test)
        {
            problem = End();
            _test = test.Groups["name"].Value;
            return LogSeverity.Error;
        }

        if (_test is null)
        {
            return LogSeverity.Info;
        }

        if (Place().Match(line) is { Success: true } place)
        {
            // The first line with a file is where the check was.
            problem = Take(new RunProblem(GetPath(place.Groups["file"].Value), GetNumber(place.Groups["line"]), 0, _message ?? "The test has failed.", _test, IsWarning: false));
            (_test, _message) = (null, null);
        }
        else if (_message is null && line.Trim() is { Length: > 0 } text && text is not ("Error Message:" or "Stack Trace:"))
        {
            _message = text;
        }

        return LogSeverity.Info;
    }

    /// <summary>All lines were read.</summary>
    /// <returns>A test that has failed and that has named no file, or <see langword="null"/>.</returns>
    public RunProblem? End()
    {
        var problem = _test is null ? null : Take(new RunProblem(null, 0, 0, _message ?? "The test has failed.", _test, IsWarning: false));
        (_test, _message) = (null, null);
        return problem;
    }

    private RunProblem? Take(RunProblem problem) => _found.Add(problem) ? problem : null;

    private string? GetPath(string file)
    {
        try
        {
            return Path.GetFullPath(file.Trim(), folder);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static int GetNumber(Group group) => int.TryParse(group.ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0;

    // Program.cs(12,5): error CS0103: The name 'x' does not exist [/src/App.csproj]
    // The form is that of MSBuild, and all its tools write it. A place can also be (12), (12,5-9) and (12,5,12,9). Without a file it is the name of the tool, and a project as a whole has no place. Some have no number.
    [GeneratedRegex("""^\s*(?:\d+>)?(?:(?<file>\S.*?)\((?<line>\d+)(?:,(?<column>\d+))?[-,\d]*\)|(?<file>(?:[A-Za-z]:)?[^:(]*\.(?:\w*proj|slnx?|props|targets))|[^\s:(]+(?: [^\s:(]+)*)\s*:\s+(?:[\w.]+ )?(?<kind>error|warning)(?:\s+(?<code>[A-Za-z]+\d+))?\s*:\s*(?<text>.*?)(?:\s+\[[^\[\]]+(?:proj|slnx?)(?:::[^\]]*)?\])?$""", RegexOptions.ExplicitCapture)]
    private static partial Regex Message();

    // Failed!  - Failed:     1, Passed:   206, Skipped:     2, Total:   208, Duration: 54 s - Editor.Tests.dll (net11.0)
    [GeneratedRegex("""^\w+!\s+- Failed:\s+(?<failed>\d+), Passed:\s+(?<passed>\d+), Skipped:\s+(?<skipped>\d+),""", RegexOptions.ExplicitCapture)]
    private static partial Regex Summary();

    //   Failed Numbers_AreRight (3,4) [12 ms]
    [GeneratedRegex("""^\s*[Ff]ailed (?<name>\S.*?) [\[(](?:< )?\d[\d.,: a-z]*[\])]$""", RegexOptions.ExplicitCapture)]
    private static partial Regex FailedTest();

    //    at App.Tests.Numbers_AreRight() in /src/Tests.cs:line 12
    [GeneratedRegex("""^\s*at .+ in (?<file>.+):(?:line )?(?<line>\d+)$""", RegexOptions.ExplicitCapture)]
    private static partial Regex Place();
}
