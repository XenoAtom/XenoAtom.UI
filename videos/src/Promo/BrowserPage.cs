// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Videos.Promo;

/// <summary>A page in a browser without a window, which this tool drives with the protocol of its developer tools.</summary>
internal sealed class BrowserPage : IAsyncDisposable
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan s_closeTimeout = TimeSpan.FromSeconds(3);

    private readonly Process _browser;
    private readonly string _profile;
    private readonly ClientWebSocket _socket = new();
    private readonly ArrayBufferWriter<byte> _message = new(4 << 20);
    private int _lastId;

    private BrowserPage(Process browser, string profile) => (_browser, _profile) = (browser, profile);

    /// <summary>Opens a page, and waits until it says that it is ready.</summary>
    /// <exception cref="VideosException">There is no browser, or the page has an error.</exception>
    public static async Task<BrowserPage> OpenAsync(Uri address, int width, int height, CancellationToken cancellationToken)
    {
        var browser = FindBrowser();
        var profile = Directory.CreateTempSubdirectory("xenoatom-videos-").FullName;
        var start = ProcessRunner.CreateStart(
            browser,
            [
                "--headless=new", "--remote-debugging-port=0", $"--user-data-dir={profile}", $"--window-size={width},{height}", "--hide-scrollbars", "--force-device-scale-factor=1",
                "--no-first-run", "--no-default-browser-check", "--disable-extensions", "--disable-sync", "--disable-background-networking", "--mute-audio",
                "--disable-background-timer-throttling", "--disable-renderer-backgrounding", "--disable-backgrounding-occluded-windows", "--force-color-profile=srgb",

                // The GPU decodes only a few videos at once. Several browsers that each show many of them wait for it forever.
                "--disable-accelerated-video-decode", "about:blank",
            ]);
        var page = new BrowserPage(ProcessRunner.Start(start), profile);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(s_timeout);
            await page._socket.ConnectAsync(await page.FindSocketAsync(timeout.Token), timeout.Token);
            await page.SendAsync("Emulation.setDeviceMetricsOverride", new JsonObject { ["width"] = width, ["height"] = height, ["deviceScaleFactor"] = 1, ["mobile"] = false }, cancellationToken);
            await page.SendAsync("Page.navigate", new JsonObject { ["url"] = address.AbsoluteUri }, cancellationToken);
            return page;
        }
        catch (Exception exception)
        {
            await page.DisposeAsync();
            throw exception is OperationCanceledException && !cancellationToken.IsCancellationRequested ? new VideosException("The browser has not started in time.", exception) : exception;
        }
    }

    /// <summary>Runs JavaScript, waits for its promise, and returns what it gives.</summary>
    /// <exception cref="VideosException">It has thrown.</exception>
    public async Task<JsonElement> EvaluateAsync(string script, CancellationToken cancellationToken)
    {
        var answer = await SendAsync("Runtime.evaluate", new JsonObject { ["expression"] = script, ["awaitPromise"] = true, ["returnByValue"] = true }, cancellationToken);
        if (answer.TryGetProperty("exceptionDetails", out var details))
        {
            var text = details.TryGetProperty("exception", out var exception) && exception.TryGetProperty("description", out var description) ? description.GetString() : details.GetProperty("text").GetString();
            throw new VideosException($"The page has an error: {text}");
        }

        return answer.GetProperty("result").TryGetProperty("value", out var value) ? value : default;
    }

    /// <summary>Gets what the page shows now.</summary>
    /// <returns>A PNG file.</returns>
    public async Task<byte[]> TakePictureAsync(CancellationToken cancellationToken)
        => (await SendAsync("Page.captureScreenshot", new JsonObject { ["format"] = "png", ["optimizeForSpeed"] = true }, cancellationToken)).GetProperty("data").GetBytesFromBase64();

    public async ValueTask DisposeAsync()
    {
        using (var timeout = new CancellationTokenSource(s_closeTimeout))
        {
            try
            {
                // The program that was started is not always the browser itself: Edge starts another one and ends.
                await SendAsync("Browser.close", [], timeout.Token);
            }
            catch (Exception exception) when (exception is VideosException or InvalidOperationException or OperationCanceledException)
            {
                // It was never there, or has gone already.
            }
        }

        _socket.Dispose();
        try
        {
            _browser.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // It has ended.
        }

        _browser.Dispose();
        for (var attempt = 0; attempt < 20; attempt++)
        {
            try
            {
                Directory.Delete(_profile, recursive: true);
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Its processes let the files go a moment later.
                await Task.Delay(100);
            }
        }
    }

    private async Task<Uri> FindSocketAsync(CancellationToken cancellationToken)
    {
        // Nobody needs what it writes, and it would wait when nobody reads it.
        _ = _browser.StandardOutput.ReadToEndAsync(CancellationToken.None);
        _ = _browser.StandardError.ReadToEndAsync(CancellationToken.None);
        using var client = new HttpClient();
        for (; ; await Task.Delay(50, cancellationToken))
        {
            // The browser writes its port there.
            string port;
            try
            {
                port = (await File.ReadAllLinesAsync(Path.Join(_profile, "DevToolsActivePort"), cancellationToken)).FirstOrDefault("");
            }
            catch (IOException)
            {
                continue;
            }

            if (port.Length == 0)
            {
                continue;
            }

            using var list = JsonDocument.Parse(await client.GetStringAsync(new Uri($"http://127.0.0.1:{port}/json/list"), cancellationToken));
            foreach (var target in list.RootElement.EnumerateArray())
            {
                if (target.GetProperty("type").GetString() == "page")
                {
                    return new Uri(target.GetProperty("webSocketDebuggerUrl").GetString()!);
                }
            }
        }
    }

    private async Task<JsonElement> SendAsync(string method, JsonObject parameters, CancellationToken cancellationToken)
    {
        // A page that never answers must not hold the others.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(s_timeout);
        var id = ++_lastId;
        var request = JsonSerializer.SerializeToUtf8Bytes(new JsonObject { ["id"] = id, ["method"] = method, ["params"] = parameters });
        try
        {
            await _socket.SendAsync(request, WebSocketMessageType.Text, endOfMessage: true, timeout.Token);
            while (true)
            {
                _message.ResetWrittenCount();
                ValueWebSocketReceiveResult part;
                do
                {
                    part = await _socket.ReceiveAsync(_message.GetMemory(1 << 20), timeout.Token);
                    _message.Advance(part.Count);
                }
                while (!part.EndOfMessage);

                if (part.MessageType == WebSocketMessageType.Close)
                {
                    throw new VideosException("The browser has closed the page.");
                }

                var reader = new Utf8JsonReader(_message.WrittenSpan);
                var answer = JsonElement.ParseValue(ref reader);
                if (!answer.TryGetProperty("id", out var number) || number.GetInt32() != id)
                {
                    // An event that nobody has asked for.
                    continue;
                }

                return answer.TryGetProperty("error", out var error) ? throw new VideosException($"The browser refuses {method}: {error.GetProperty("message").GetString()}") : answer.GetProperty("result");
            }
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new VideosException($"The browser does not answer {method}.", exception);
        }
        catch (WebSocketException exception)
        {
            throw new VideosException($"The browser has gone: {exception.Message}", exception);
        }
    }

    /// <summary>Finds Chrome or Edge, which draw the page in the same way.</summary>
    private static string FindBrowser()
    {
        IEnumerable<string> places;
        if (OperatingSystem.IsWindows())
        {
            places = new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData }
                .SelectMany(static folder => new[] { @"Google\Chrome\Application\chrome.exe", @"Microsoft\Edge\Application\msedge.exe" }.Select(file => Path.Join(Environment.GetFolderPath(folder), file)));
        }
        else if (OperatingSystem.IsMacOS())
        {
            places = ["/Applications/Google Chrome.app/Contents/MacOS/Google Chrome", "/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge"];
        }
        else
        {
            places = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
                .SelectMany(static folder => new[] { "google-chrome", "chromium", "microsoft-edge" }.Select(name => Path.Join(folder, name)));
        }

        return places.FirstOrDefault(File.Exists) ?? throw new VideosException("Chrome or Edge is needed for the promotional videos, and none of them is installed.");
    }
}
