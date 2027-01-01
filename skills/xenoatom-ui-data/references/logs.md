# Logs

```csharp
var log = new LogDocument();                        // outlives the view
new LogView(log) { Name = "Build", ShowsTime = false }.SearchText(() => term.Value).Filter(() =>
{
    var least = level.Value;
    return line => line.Severity >= least;
});

log.Add("Panel.cs");                                // any thread
log.Add(LogSeverity.Error, "test", "Grid_SharesItsRoom has failed");      // severity, source, text
```

- It follows the newest line until the user scrolls up. `IsFollowing` reads and sets this.
- The document keeps the newest 64 MiB: `new LogDocument { Limit = 4 << 20 }`. No own limit, no queue, no throttle.
- Text can be selected over many lines and copied. `FindNext()`, `FindPrevious()`, F3. `Wrapping = TextWrapping.Wrap`.
- Color codes of a terminal are shown as colors, all other codes are ignored.
- Severities: `Trace`, `Debug`, `Info`, `Warning`, `Error`, `Critical`.
- `LogView` scrolls itself: no `ScrollViewer`, and room from `.Grow(1)` or the center of an `EdgeLayout`.

## Output of a program

```csharp
var build = new Command("Build", async context =>
{
    var start = new System.Diagnostics.ProcessStartInfo("dotnet", "build") { RedirectStandardOutput = true, RedirectStandardError = true };
    using var process = System.Diagnostics.Process.Start(start)!;
    using var stop = context.CancellationToken.Register(() => process.Kill(entireProcessTree: true));
    await Task.WhenAll(ReadAsync(process.StandardOutput), ReadAsync(process.StandardError));
    await process.WaitForExitAsync();
    log.Add(process.ExitCode == 0 ? LogSeverity.Info : LogSeverity.Error, $"Ended with {process.ExitCode}");

    async Task ReadAsync(StreamReader reader)
    {
        while (await reader.ReadLineAsync() is { } line)
        {
            log.Add(line);
        }
    }
});
new HStack(new Button(build), new Button("Stop").IsEnabled(() => build.IsRunning).Click(build.Cancel)).Spacing(8);
```

`Microsoft.Extensions.Logging`: write a provider whose logger calls `log.Add(severity, category, text)`. More: <https://xenoatom.github.io/ui/docs/logs.md>

Whole code, in the folder of this skill: `samples/LogSample.cs`.
