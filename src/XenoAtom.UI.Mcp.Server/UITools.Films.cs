// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Mcp.Server;

// Films: what a window shows, as one animated picture.
partial class UITools
{
    private const int MaxFilms = 2;
    private const int DefaultFilmPixels = 1_000_000;

    private readonly List<Film> _films = [];

    private async Task<string> StartFilmAsync(UIToolArguments arguments, CancellationToken cancellationToken)
    {
        var (entry, app) = await ConnectToAsync(arguments, cancellationToken).ConfigureAwait(false);
        VerifyHasRoom();

        var window = (await app.ProbeAsync(new ProbeRequest(arguments.GetText("node")), cancellationToken).ConfigureAwait(false)).Window ?? throw new UIToolException("There is no window.");
        var film = await Film.StartAsync(
            entry, app, new CaptureRequest(arguments.GetText("node") ?? window, Scale: arguments.GetNumber("scale") ?? 1, MaxPixels: arguments.GetCount("max_pixels", DefaultFilmPixels, CaptureRequest.DefaultMaxPixels), HasPointers: true),
            cancellationToken).ConfigureAwait(false);
        lock (_lock)
        {
            if (!IsRunning() && _films.Count < MaxFilms)
            {
                _films.Add(film);
                return $"{entry.Name} is filmed now, with the pointers of the agents. Do what it shall show, then call ui_record with save and a path that ends with .png. Pauses are cut to {Film.LongestStill.TotalSeconds.ToString(CultureInfo.InvariantCulture)} second.";
            }
        }

        // Another call was faster.
        await film.StopAsync().ConfigureAwait(false);
        VerifyHasRoom();
        throw new UIToolException("Another film has just ended. Call this again.");

        bool IsRunning() => _films.Exists(other => other.Entry.Key == entry.Key);

        void VerifyHasRoom()
        {
            lock (_lock)
            {
                if (IsRunning() || _films.Count >= MaxFilms)
                {
                    throw new UIToolException(IsRunning()
                        ? $"A film of {entry.Name} runs already. save with a path that ends with .png writes it, and close ends it without a file."
                        : $"{MaxFilms} films run already. End one with save or close.");
                }
            }
        }
    }

    private async Task<string> SaveFilmAsync(UIToolArguments arguments, string path, CancellationToken cancellationToken)
    {
        var film = FindFilm(arguments.GetText("app")) ?? throw new UIToolException("No film runs. Begin with the action film. The file of a recording ends with .xaui-recording.");
        var overwrite = arguments.GetFlag("overwrite");
        VerifyIsNew(path, overwrite, "and the film goes on");
        var pictures = await film.FinishAsync().ConfigureAwait(false);
        using var file = new MemoryStream();
        pictures.Write(file);
        await WriteFileAsync(path, file.GetBuffer().AsMemory(0, (int)file.Length), overwrite, "and the film has ended, but is kept for another path").ConfigureAwait(false);
        lock (_lock)
        {
            _films.Remove(film);
        }

        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"Saved {pictures.Count} pictures of {pictures.Duration.TotalSeconds:0.0} seconds into {path}, {(file.Length + 1023) / 1024} KB. It is an animated PNG, which a browser plays.");
        return text.Append(film.End is { } end ? $"\n{end}" : "").ToString();
    }

    private Film? FindFilm(string? name)
    {
        lock (_lock)
        {
            return name is null ? _films is [var only] ? only : null : _films.Find(film => film.Entry.Key == name || film.Entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }
    }

    private static void VerifyIsNew(string path, bool overwrite, string goesOn)
    {
        if (!overwrite && File.Exists(path))
        {
            throw new UIToolException($"{path} is there already. Nothing was written, {goesOn}. Choose another name, or give overwrite to replace the file.");
        }
    }

    /// <summary>Writes a file. The system itself looks again whether there is one, so none that has just come is lost.</summary>
    private static async Task WriteFileAsync(string path, ReadOnlyMemory<byte> bytes, bool overwrite, string goesOn)
    {
        try
        {
            var file = new FileStream(path, overwrite ? FileMode.Create : FileMode.CreateNew, FileAccess.Write);
            await using (file.ConfigureAwait(false))
            {
                await file.WriteAsync(bytes, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (IOException) when (!overwrite && File.Exists(path))
        {
            VerifyIsNew(path, overwrite, goesOn);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new UIToolException($"{path} could not be written, {goesOn}. {exception.Message}");
        }
    }
}
