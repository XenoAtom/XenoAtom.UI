// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Controls;

/// <summary>Takes a color from the screen for a <see cref="ColorPanel"/>, with the pipette of the system.</summary>
internal sealed class ColorPipette(ColorPanel panel)
{
    // The color that is on its way. Of several only the last one counts.
    private Request? _request;

    // The question whether there is one. The system can answer late, or never, and a control that is gone does not wait for it.
    private Question? _question;

    /// <summary>Asks the system for the first time, so that the answer is there when a panel opens. Then no button comes later than the rest.</summary>
    public static async void Prepare(Application? application)
    {
        if (application?.ColorSampler is { } sampler)
        {
            await sampler.CanPickAsync();
        }
    }

    /// <summary>Shows the button where the system has a pipette.</summary>
    public void Look()
    {
        if (panel.SystemWindow?.Application?.ColorSampler is { } sampler)
        {
            _question = new Question { Pipette = this };
            Ask(sampler, _question);
        }
        else
        {
            Show(canPick: false);
        }
    }

    /// <summary>Shows the pipette.</summary>
    public void Pick()
    {
        if (panel.CanChange && panel.SystemWindow?.Application is { ColorSampler: { } sampler } application)
        {
            Drop();
            application.ColorRequest = _request = new Request(this, application);
            Pick(sampler, _request);
        }
    }

    /// <summary>Forgets what has not come yet, because the control goes.</summary>
    public void Leave()
    {
        _question?.Pipette = null;
        _question = null;
        Drop();
    }

    private void Drop()
    {
        if (_request is { } request)
        {
            _request = null;
            request.Drop();
        }
    }

    private void Show(bool canPick) => panel.HasPipette = canPick;

    private static async void Ask(IPlatformColorSampler sampler, Question question)
    {
        var canPick = await sampler.CanPickAsync();
        question.Pipette?.Show(canPick);
    }

    // Like a handler of an event: nobody waits for the end, and an exception goes to the application. It knows only the request, so a control that is gone does not stay in
    // memory until the person has chosen.
    private static async void Pick(IPlatformColorSampler sampler, Request request)
    {
        Color? color = null;
        try
        {
            color = await sampler.PickAsync(request.Token);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or OperationCanceledException)
        {
            // The system does not show it, the control has gone, or the application ends. The color stays.
        }

        request.End(color);
    }

    private void End(Color? color)
    {
        _request = null;
        if (color is { } value && panel.IsEffectivelyEnabled)
        {
            panel.Take(value);
        }
    }

    private sealed class Question
    {
        /// <summary>Gets or sets who asks, or <see langword="null"/> when nobody wants the answer any more.</summary>
        public ColorPipette? Pipette { get; set; }
    }

    private sealed class Request(ColorPipette pipette, Application application)
    {
        private readonly CancellationTokenSource _cancellation = new();

        // Null when nobody wants the color any more.
        private ColorPipette? _pipette = pipette;

        public CancellationToken Token => _cancellation.Token;

        public void End(Color? color)
        {
            var pipette = _pipette;
            Leave();
            _cancellation.Dispose();
            pipette?.End(color);
        }

        public void Drop()
        {
            Leave();
            _cancellation.Cancel();
        }

        private void Leave()
        {
            _pipette = null;
            if (ReferenceEquals(application.ColorRequest, this))
            {
                application.ColorRequest = null;
            }
        }
    }
}
