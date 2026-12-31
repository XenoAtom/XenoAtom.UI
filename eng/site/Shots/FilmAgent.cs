// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Mcp.Agents;
using XenoAtom.UI.Testing;

namespace Shots;

/// <summary>An agent in a moving picture. The library draws its pointer, and moves it as in an app that an agent uses.</summary>
internal sealed class FilmAgent
{
    private readonly Film _film;
    private readonly SizeF64 _room;
    private readonly AgentPointer _pointer;

    /// <param name="film">The moving picture.</param>
    /// <param name="name">The name beside the pointer.</param>
    /// <param name="room">The size of the window.</param>
    /// <param name="start">Where the pointer is first.</param>
    public FilmAgent(Film film, string name, SizeF64 room, PointF64 start)
    {
        (_film, _room) = (film, room);
        _pointer = new AgentPointer(new Agent(1) { Name = name, ShortName = name }) { Position = start, IsShown = true, IsActing = true };
        film.App.Run(() => _pointer.Label = AgentPainter.CreateLabel(Application.Current.Texts, name, _pointer.Agent.Color, scale: 1));
        film.Over = (PictureRecorder frame, in Matrix3x2F64 transform) => _pointer.Draw(frame, _room, transform, film.Time, hasMotion: true);
    }

    /// <summary>Goes to a node and clicks it.</summary>
    public void Click(TestNode node)
    {
        var bounds = node.Bounds;
        var to = new PointF64(bounds.Left + (bounds.Width / 2), bounds.Top + (bounds.Height / 2));
        var from = _pointer.Position;
        var duration = AgentWay.GetDuration(Math.Sqrt(Math.Pow(to.X - from.X, 2) + Math.Pow(to.Y - from.Y, 2)));
        var way = new AgentWay(from, to, duration, sends: true);
        var begin = _film.Time;
        way.TryMove(begin, out _, out _);
        _pointer.Node = bounds;
        _film.Pass(Math.Max(.15, duration.TotalSeconds), _ =>
        {
            way.TryMove(_film.Time + Film.FrameTime, out var place, out var _);
            _pointer.Position = place;
            _film.App.MovePointer(place);
        });
        _pointer.IsDown = true;
        _film.Pass(.1);
        _pointer.IsDown = false;
        _pointer.Click(_film.Time);
        node.Click();
    }
}
