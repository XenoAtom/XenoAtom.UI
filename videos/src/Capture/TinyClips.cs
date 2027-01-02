// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Videos.Capture;

/// <summary>Controls the app Tiny Clips with its command line, which knows how to reach it and has the permission that the user has given.</summary>
/// <remarks>https://github.com/jamesmontemagno/tiny-clips/blob/main/docs/agent-integration.md</remarks>
internal static class TinyClips
{
    private const string Setup = "Start Tiny Clips, turn on Settings > Agent control, and run: tinyclips pair --name videos --scopes read,capture,record,settings";

    /// <summary>Sends a command and returns its result.</summary>
    /// <exception cref="VideosException">Tiny Clips is not there, or has refused.</exception>
    public static async Task<JsonNode> CallAsync(string command, JsonObject? parameters = null, CancellationToken cancellationToken = default)
    {
        string[] arguments = parameters is null ? ["call", command] : ["call", command, "--params", parameters.ToJsonString()];
        var text = await ProcessRunner.RunAsync("tinyclips", arguments, cancellationToken, allowsFailure: true);
        JsonNode? answer;
        try
        {
            answer = JsonNode.Parse(text);
        }
        catch (JsonException exception)
        {
            throw new VideosException($"Tiny Clips has answered {command} with something that is no JSON. {Setup}", exception);
        }

        return answer?["error"] is { } error
            ? throw new VideosException($"Tiny Clips has refused {command}: {error["message"]} {((string?)error["code"] is "not_running" or "automation_disabled" or "unauthorized" or "missing_scope" ? Setup : "")}".TrimEnd())
            : answer ?? throw new VideosException($"Tiny Clips has not answered {command}. {Setup}");
    }

    /// <summary>Starts to record a window.</summary>
    /// <param name="title">The title of the window.</param>
    /// <param name="cancellationToken">Ends the wait. Nothing is recorded then.</param>
    public static async Task<Recording> StartWindowAsync(string title, CancellationToken cancellationToken)
    {
        // A window that has just opened needs a moment until the system lists it.
        for (var i = 0; i < 20; i++)
        {
            var targets = await CallAsync("capture.targets", new JsonObject { ["kind"] = "windows" }, cancellationToken);
            if (targets["windows"]!.AsArray().FirstOrDefault(window => (string?)window!["title"] == title) is { } window)
            {
                // The videos that the user has made in the last minutes.
                var since = DateTimeOffset.Now.AddMinutes(-10);
                var recording = new Recording(since, [.. await GetVideosAsync(since, cancellationToken)]);
                try
                {
                    await CallAsync("recording.startVideo", new JsonObject { ["mode"] = "window", ["windowId"] = (string)window["id"]!, ["microphone"] = false, ["camera"] = false }, cancellationToken);
                    await WaitForStateAsync("recording", cancellationToken);
                    return recording;
                }
                catch
                {
                    await recording.DiscardAsync();
                    throw;
                }
            }

            await Task.Delay(200, cancellationToken);
        }

        throw new VideosException($"Tiny Clips sees no window with the title \"{title}\".");
    }

    private static async Task<IEnumerable<string>> GetVideosAsync(DateTimeOffset since, CancellationToken cancellationToken)
        => (await CallAsync("library.list", new JsonObject { ["kind"] = "video", ["since"] = since.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture) }, cancellationToken))["items"]!.AsArray()
            .Select(static video => (string)video!["path"]!);

    /// <summary>Makes sure that nobody records something now.</summary>
    public static async Task VerifyIsIdleAsync(CancellationToken cancellationToken)
    {
        var status = await CallAsync("recording.status", cancellationToken: cancellationToken);
        if ((string?)status["state"] != "idle")
        {
            throw new VideosException("Tiny Clips records something already. End it first.");
        }
    }

    private static async Task WaitForStateAsync(string state, CancellationToken cancellationToken)
    {
        for (var i = 0; i < 200; i++)
        {
            var status = await CallAsync("recording.status", cancellationToken: cancellationToken);
            if (status["error"] is { } error)
            {
                throw new VideosException($"Tiny Clips cannot record: {error["message"]}");
            }

            if ((string?)status["state"] == state && (state != "idle" || !(bool)status["busy"]!))
            {
                return;
            }

            await Task.Delay(50, cancellationToken);
        }

        throw new VideosException($"Tiny Clips does not become {state}.");
    }

    /// <summary>A recording that goes on.</summary>
    /// <param name="since">A time before it.</param>
    /// <param name="others">The videos since then that somebody else has made.</param>
    internal sealed class Recording(DateTimeOffset since, HashSet<string> others)
    {
        /// <summary>Ends the recording and returns its file. Nobody can cancel this, because nobody else ends it.</summary>
        public async Task<string> StopAsync()
        {
            await CallAsync("recording.stop");
            await WaitForStateAsync("idle", CancellationToken.None);

            // The answer of a stop does not name the file. Only one video can be recorded at a time, so it is the new one.
            for (var i = 0; i < 20; i++)
            {
                string[] videos = [.. (await GetVideosAsync(since, CancellationToken.None)).Where(path => !others.Contains(path))];
                if (videos.Length > 1)
                {
                    throw new VideosException("Tiny Clips has more than one new video, so nobody knows which one is the recording. Record again, and use nothing else of it meanwhile.");
                }

                if (videos.Length == 1)
                {
                    return videos[0];
                }

                await Task.Delay(250);
            }

            throw new VideosException("Tiny Clips has saved no video.");
        }

        /// <summary>Ends a recording whose start has failed, when there is one, and deletes its file.</summary>
        public async Task DiscardAsync()
        {
            try
            {
                // A start that nobody has waited for can still come.
                for (var i = 0; i < 10; i++)
                {
                    if ((string?)(await CallAsync("recording.status"))["state"] != "idle")
                    {
                        File.Delete(await StopAsync());
                        return;
                    }

                    await Task.Delay(100);
                }
            }
            catch (VideosException exception)
            {
                Log.Warn($"Look whether Tiny Clips still records: {exception.Message}");
            }
        }
    }
}
