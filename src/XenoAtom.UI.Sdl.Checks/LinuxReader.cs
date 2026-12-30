// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>A client of AT-SPI in a process of its own, as Orca is one: the script <c>eng/windows/reader.py</c>.</summary>
internal sealed class LinuxReader : RealReader
{
    private readonly Process _process;

    public LinuxReader()
    {
        var script = Environment.GetEnvironmentVariable("CHECK_READER") ?? throw new CheckSkippedException("It needs eng/windows/with-reader.sh.");
        _process = Process.Start(new ProcessStartInfo("python3", [script]) { RedirectStandardInput = true, RedirectStandardOutput = true })!;
    }

    public override bool CanLeave => true;

    public override Task SetListening(bool isListening) => Ask("enable", null, null, ("value", isListening));

    public override async Task<IReadOnlyList<ReaderElement>> Read(Window window) => [.. (await Ask("read", window))!.AsArray().Select(static node =>
    {
        var bounds = node!["bounds"]!.AsArray();
        return new ReaderElement(
            (string)node["role"]!,
            (string?)node["name"] ?? "",
            (string?)node["value"] ?? "",
            (bool)node["isFocused"]!,
            (bool)node["isEnabled"]!,
            RectF64.FromSize((double)bounds[0]!, (double)bounds[1]!, (double)bounds[2]!, (double)bounds[3]!));
    })];

    public override Task Press(Window window, string name) => Ask("press", window, name);

    public override Task Select(Window window, string name, int start, int length) => Ask("select", window, name, ("start", start), ("length", length));

    public override async Task<(int Start, int Length)> GetSelection(Window window, string name) => await Ask("selection", window, name) is JsonArray part ? ((int)part[0]!, (int)part[1]!) : default;

    public override Task SetValue(Window window, string name, string value) => Ask("set", window, name, ("value", value));

    public override async Task<string?> GetFocus(Window window) => (string?)await Ask("focus", window);

    public override async Task<IReadOnlyList<string>> GetEvents() => [.. (await Ask("events", null))!.AsArray().Select(static node => node!.ToJsonString())];

    public override async ValueTask DisposeAsync()
    {
        _process.StandardInput.Close();
        using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            await _process.WaitForExitAsync(patience.Token);
        }
        catch (OperationCanceledException)
        {
            _process.Kill();
        }

        _process.Dispose();
    }

    /// <summary>Ends the reader so that Python writes where it waits, also inside of a library.</summary>
    private async Task ShowStack()
    {
        using (var kill = Process.Start("kill", ["-ABRT", _process.Id.ToString(CultureInfo.InvariantCulture)]))
        {
            await kill.WaitForExitAsync();
        }

        using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            await _process.WaitForExitAsync(patience.Token);
        }
        catch (OperationCanceledException)
        {
            _process.Kill();
        }
    }

    private async Task<JsonNode?> Ask(string what, Window? window, string? name = null, params (string Name, JsonNode Value)[] more)
    {
        var request = new JsonObject { ["do"] = what, ["pid"] = Environment.ProcessId, ["window"] = window?.Title, ["name"] = name };
        foreach (var (key, value) in more)
        {
            request[key] = value;
        }

        await _process.StandardInput.WriteLineAsync(request.ToJsonString());
        await _process.StandardInput.FlushAsync();
        string? line;
        using (var patience = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
        {
            try
            {
                line = await _process.StandardOutput.ReadLineAsync(patience.Token);
            }
            catch (OperationCanceledException)
            {
                await ShowStack();
                throw new CheckFailedException($"The screen reader has no answer after 15 seconds: {request.ToJsonString()}");
            }
        }

        if (line is null)
        {
            throw new CheckFailedException($"The screen reader has ended: {request.ToJsonString()}");
        }

        var answer = JsonNode.Parse(line)!;
        return answer["error"] is { } error
            ? what is "read" ? new JsonArray() : what is "focus" or "selection" ? null : throw new CheckFailedException($"{what} {name}: {error}")
            : answer["result"];
    }
}
