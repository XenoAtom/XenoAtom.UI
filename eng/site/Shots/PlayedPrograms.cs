// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;

namespace Shots;

/// <summary>Git and dotnet for the played project of the editor: a branch with a few changes, and a build that finds something.</summary>
/// <param name="folder">The path of the project.</param>
internal sealed class PlayedPrograms(string folder) : IPrograms
{
    public Task<ProgramResult> ReadAsync(ProgramCall call, CancellationToken cancellationToken = default)
        => Task.FromResult(new ProgramResult(0, call.Arguments.Contains("status") ? Status : call.Arguments.Contains("diff") ? Difference : "\n", ""));

    public async Task<int> RunAsync(ProgramCall call, Action<string> onLine, CancellationToken cancellationToken = default)
    {
        await Task.Yield();
        foreach (var line in Build.Split('\n'))
        {
            onLine(line.Replace("~/", folder + Path.DirectorySeparatorChar, StringComparison.Ordinal));
        }

        return 1;
    }

    private static string Status { get; } = string.Join('\0',
        "# branch.oid 5d1c8e0",
        "# branch.head spring-tides",
        "# branch.upstream origin/spring-tides",
        "# branch.ab +2 -0",
        "1 .M N... 100644 100644 100644 5d1c8e0 5d1c8e0 src/Tideline/TideTable.cs",
        "1 .M N... 100644 100644 100644 5d1c8e0 5d1c8e0 src/Tideline/Station.cs",
        "1 .M N... 100644 100644 100644 5d1c8e0 5d1c8e0 data/settings.jsonc",
        "1 .M N... 100644 100644 100644 5d1c8e0 5d1c8e0 readme.md",
        "? data/brest-2026-07.csv",
        "");

    // The new lines are those of the file.
    private const string Difference = """
        diff --git a/src/Tideline/TideTable.cs b/src/Tideline/TideTable.cs
        --- a/src/Tideline/TideTable.cs
        +++ b/src/Tideline/TideTable.cs
        @@ -5,8 +5,8 @@ namespace Tideline;
         /// <summary>The times of high and low water at a station.</summary>
         public sealed class TideTable(Station station)
         {
        -    // An hour is short enough for most harbors.
        -    private static readonly TimeSpan s_step = TimeSpan.FromMinutes(60);
        +    // Between two of them the water never turns twice.
        +    private static readonly TimeSpan s_step = TimeSpan.FromMinutes(20);
         
             /// <summary>Gets the station.</summary>
             public Station Station => station;
        @@ -19,17 +19,18 @@ public sealed class TideTable(Station station)
                 ArgumentOutOfRangeException.ThrowIfNegativeOrZero(days);
                 var end = from.AddDays(days);
        -        var before = station.GetLevel(from - s_step);
        -        var level = station.GetLevel(from);
        +        var (before, level) = (station.GetLevel(from - s_step), station.GetLevel(from));
                 for (var time = from; time < end; time += s_step)
                 {
                     var next = station.GetLevel(time + s_step);
                     if (level > before != next > level)
                     {
        -                yield return new Tide(time, level, level > before);
        +                // The turn is in one of the two steps around this time.
        +                var turn = Narrow(time - s_step, time + s_step, isHigh: level > before);
        +                yield return new Tide(turn, station.GetLevel(turn), level > before);
                     }
         
                     (before, level) = (level, next);
                 }
             }

        """;

    private const string Build = """
          Determining projects to restore...
          All projects are up-to-date for restore.
          Tideline -> ~/src/Tideline/bin/Debug/net11.0/Tideline.dll
          Tideline.Cli -> ~/src/Tideline.Cli/bin/Debug/net11.0/Tideline.Cli.dll
        ~/tests/Tideline.Tests/TideTableTests.cs(21,13): warning CS0219: The variable 'first' is assigned but its value is never used [~/tests/Tideline.Tests/Tideline.Tests.csproj]
        ~/tests/Tideline.Tests/TideTableTests.cs(27,36): error CS1061: 'TideTable' does not contain a definition for 'FindNext' [~/tests/Tideline.Tests/Tideline.Tests.csproj]

        Build FAILED.

        ~/tests/Tideline.Tests/TideTableTests.cs(21,13): warning CS0219: The variable 'first' is assigned but its value is never used [~/tests/Tideline.Tests/Tideline.Tests.csproj]
        ~/tests/Tideline.Tests/TideTableTests.cs(27,36): error CS1061: 'TideTable' does not contain a definition for 'FindNext' [~/tests/Tideline.Tests/Tideline.Tests.csproj]
            1 Warning(s)
            1 Error(s)

        Time Elapsed 00:00:03.12
        """;
}
