// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Videos.Capture;

namespace Videos.Promo;

/// <summary>
/// Gives a browser on this computer the page of a promotional video and what it uses: <c>/&lt;event&gt;/</c> and <c>/shared/</c> from <c>promos/</c>, <c>/fonts/</c> of
/// the website, <c>/img/</c> with the logo, <c>/bands/</c> with the colored bands of the website, <c>/clips/</c>, <c>/music</c>, and <c>/promo.json</c> with what the code says about the event.
/// </summary>
internal sealed class PromoServer : IAsyncDisposable
{
    private readonly WebApplication _application;

    private PromoServer(WebApplication application, Uri page) => (_application, Page) = (application, page);

    /// <summary>Gets the address of the page.</summary>
    public Uri Page { get; }

    /// <summary>Starts it.</summary>
    /// <param name="videoEvent">The event.</param>
    /// <param name="promo">Its video.</param>
    /// <param name="music">The music for a browser, or <see langword="null"/>.</param>
    /// <param name="port">The port, or 0 for a free one.</param>
    /// <param name="cancellationToken">Ends the start.</param>
    public static async Task<PromoServer> StartAsync(VideoEvent videoEvent, PromoVideo promo, string? music, int port, CancellationToken cancellationToken)
    {
        if (!File.Exists(Path.Join(videoEvent.PromoFolder, "index.html")))
        {
            throw new VideosException($"There is no page {Path.Join(videoEvent.PromoFolder, "index.html")}.");
        }

        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, port));
        var application = builder.Build();
        application.UseDefaultFiles(new DefaultFilesOptions { FileProvider = new PhysicalFileProvider(Folders.Promos) });
        Serve("", Folders.Promos);
        Serve("/fonts", Path.Join(Folders.Root, "site", "fonts"));
        Serve("/img", Path.Join(Folders.Root, "img"));
        Serve("/bands", Path.Join(Folders.Root, "site", ".lunet", "includes"));
        Serve("/clips", PromoClips.GetFolder(videoEvent));
        application.MapGet("/", () => Results.Redirect($"/{videoEvent.Name}/"));
        application.MapGet("/promo.json", () => Results.Json(new
        {
            videoEvent.Name,
            promo.Title,
            promo.BeatsPerMinute,
            PromoVideo.FrameRate,
            FirstBeat = promo.FirstBeat.TotalSeconds,
            MusicStart = promo.MusicStart.TotalSeconds,
            HasMusic = music is not null,
            Clips = videoEvent.Scenarios.Select(scenario => Clip.Read(videoEvent, scenario.Name)).OfType<Clip>().ToDictionary(static clip => clip.Name),
        }));
        if (music is not null)
        {
            application.MapGet("/music", () => Results.File(music, "audio/mp4", enableRangeProcessing: true));
        }

        try
        {
            await application.StartAsync(cancellationToken);
        }
        catch (IOException exception)
        {
            await application.DisposeAsync();
            throw new VideosException($"The port {port} is not free: {exception.Message}", exception);
        }

        var address = application.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return new PromoServer(application, new Uri($"{address}/{videoEvent.Name}/"));

        void Serve(string path, string folder) => application.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(folder),
            RequestPath = path,

            // Somebody works on the page, and sees each change at once.
            OnPrepareResponse = static context => context.Context.Response.Headers.CacheControl = "no-cache",
        });
    }

    public ValueTask DisposeAsync() => _application.DisposeAsync();
}
