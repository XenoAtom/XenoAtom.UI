// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Mcp.Agents;

/// <summary>How fast an agent uses the pointer and the keyboard.</summary>
internal enum AgentPace
{
    /// <summary>A person who watches can follow it.</summary>
    Person,

    /// <summary>In a third of the time.</summary>
    Fast,

    /// <summary>The same steps without any time between them.</summary>
    Now,
}

/// <summary>A clock that an app without a window has. It can go ahead, so that nobody waits for the time that only a person needs.</summary>
internal interface IPlayedClock
{
    /// <summary>Goes ahead. What was due until then has happened at the end, except for what takes long.</summary>
    Task SkipAsync(TimeSpan time);
}

/// <summary>What the window thread draws for one agent. Only this thread uses it.</summary>
internal sealed class AgentPointer(Agent agent)
{
    /// <summary>How long the name is there after the last act.</summary>
    public static readonly TimeSpan LabelTime = TimeSpan.FromSeconds(1.2);

    /// <summary>How long the pointer is there after the last act.</summary>
    public static readonly TimeSpan RestTime = TimeSpan.FromSeconds(2);

    /// <summary>How long it takes to go.</summary>
    public static readonly TimeSpan FadeTime = TimeSpan.FromMilliseconds(300);

    /// <summary>How long the corners around a node and the keys stay after the act.</summary>
    public static readonly TimeSpan MarkTime = TimeSpan.FromMilliseconds(500);

    private const double WritingOpacity = .35;

    private TimeSpan? _clickedAt;
    private TimeSpan? _clickedBefore;

    public Agent Agent => agent;

    /// <summary>Gets or sets the window in which it is or was, or <see langword="null"/> when it was nowhere.</summary>
    public Window? Window { get; set; }

    /// <summary>Gets or sets the place of the tip in the window.</summary>
    public PointF64 Position { get; set; }

    public bool IsShown { get; set; }

    /// <summary>Gets or sets whether it fades, and its ring grows. A user can want less motion.</summary>
    public bool HasMotion { get; set; } = true;

    /// <summary>Gets or sets the name.</summary>
    public AgentPicture? Label { get; set; }

    /// <summary>Gets or sets the shortcut that is pressed.</summary>
    public AgentPicture? Keys { get; set; }

    /// <summary>Gets or sets the node that the agent uses, beside which the label is.</summary>
    public RectF64? Node { get; set; }

    /// <summary>Gets or sets whether the node has corners around it, because the agent uses it without the pointer.</summary>
    public bool IsMarked { get; set; }

    /// <summary>Gets or sets whether a button is down.</summary>
    public bool IsDown { get; set; }

    /// <summary>Gets or sets whether it has moved since the button went down. The name would cover what is selected, so it waits for the release.</summary>
    public bool IsDragging { get; set; }

    /// <summary>Gets or sets whether the agent writes, or has written and not moved since then. As the pointer of a person, it does not cover the text.</summary>
    public bool IsWriting { get; set; }

    /// <summary>Gets or sets whether the mouse of the user is on it.</summary>
    public bool IsUnderMouse { get; set; }

    /// <summary>Gets or sets whether the agent does something now, so that nothing of it goes.</summary>
    public bool IsActing { get; set; }

    /// <summary>Gets or sets when it did something last.</summary>
    public TimeSpan ActedAt { get; set; }

    /// <summary>Gets or sets the way on which it is.</summary>
    public AgentWay? Way { get; set; }

    /// <summary>Shows that a button has gone up. The rings of two clicks are seen together.</summary>
    public void Click(TimeSpan time) => (_clickedBefore, _clickedAt) = (_clickedAt, time);

    /// <summary>Gets when something of it changes by itself, or <see langword="null"/> when nothing does.</summary>
    public TimeSpan? GetNextChange(TimeSpan now)
    {
        if (!IsShown || IsActing)
        {
            return null;
        }

        ReadOnlySpan<TimeSpan> times = [MarkTime, LabelTime, RestTime];
        foreach (var time in times)
        {
            if (ActedAt + time > now)
            {
                return ActedAt + time;
            }
        }

        return ActedAt + RestTime + FadeTime;
    }

    /// <summary>Draws it, unless it is gone.</summary>
    /// <returns>Whether the next frame has something else.</returns>
    public bool Draw(PictureRecorder frame, SizeF64 room, in Matrix3x2F64 transform, TimeSpan time, bool hasMotion)
    {
        var gone = IsActing ? 0 : (time - ActedAt - RestTime) / FadeTime;
        if (gone >= 1 || (gone > 0 && !hasMotion))
        {
            return false;
        }

        if (gone <= 0)
        {
            return DrawParts(frame, room, transform, time, hasMotion);
        }

        using (frame.Layer(1 - gone))
        {
            DrawParts(frame, room, transform, time, hasMotion);
        }

        return true;
    }

    private bool DrawParts(PictureRecorder frame, SizeF64 room, in Matrix3x2F64 transform, TimeSpan time, bool hasMotion)
    {
        var hasMarks = IsActing || time < ActedAt + MarkTime;
        if (hasMarks && IsMarked && Node is { } node)
        {
            AgentPainter.DrawMark(frame, node, agent.Color, transform);
        }

        var isRinging = DrawRing(frame, _clickedBefore, transform, time) | DrawRing(frame, _clickedAt, transform, time);
        if (IsWriting && !IsUnderMouse)
        {
            using (frame.Layer(WritingOpacity))
            {
                AgentPainter.DrawDrop(frame, Position, agent.Color, IsDown, transform);
            }
        }
        else
        {
            AgentPainter.DrawDrop(frame, Position, agent.Color, IsDown, transform);
        }

        var label = IsUnderMouse || (!IsDragging && (IsActing || time < ActedAt + LabelTime)) ? Label : null;
        var keys = hasMarks ? Keys : null;
        if (label is not null || keys is not null)
        {
            const double Gap = 3;
            var size = new SizeF64((label?.Size.Width ?? 0) + (label is null || keys is null ? 0 : Gap) + (keys?.Size.Width ?? 0), (label ?? keys)!.Size.Height);
            var place = AgentPainter.PlaceLabel(Position, size, Node, room);
            if (label is not null)
            {
                frame.Draw(label.Picture, Matrix3x2F64.CreateTranslation(place.X, place.Y) * transform);
            }

            if (keys is not null)
            {
                frame.Draw(keys.Picture, Matrix3x2F64.CreateTranslation(place.X + size.Width - keys.Size.Width, place.Y) * transform);
            }
        }

        return Way is not null || (isRinging && hasMotion);
    }

    private bool DrawRing(PictureRecorder frame, TimeSpan? clicked, in Matrix3x2F64 transform, TimeSpan time)
    {
        if (clicked is not { } start || time >= start + AgentPainter.RingTime)
        {
            return false;
        }

        AgentPainter.DrawRing(frame, Position, agent.Color, time - start, transform);
        return true;
    }
}

/// <summary>A way of the pointer, on which each frame brings it further.</summary>
internal sealed class AgentWay(PointF64 from, PointF64 to, TimeSpan duration, bool sends)
{
    private TimeSpan? _start;
    private TimeSpan _last = TimeSpan.MinValue;

    public PointF64 To => to;

    /// <summary>Gets whether the application hears of the pointer on this way. For an act without a pointer it does not.</summary>
    public bool Sends => sends;

    /// <summary>Gets what ends with the way, or when somebody else takes the pointer.</summary>
    public TaskCompletionSource Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets how long a hand needs for a distance: 150 ms and a little for each unit, at most half a second.</summary>
    public static TimeSpan GetDuration(double distance) => TimeSpan.FromMilliseconds(Math.Min(500, 150 + (.4 * distance)));

    /// <summary>Finds the place at a time.</summary>
    /// <returns>Whether it is a new time. Several windows draw at the same one.</returns>
    public bool TryMove(TimeSpan time, out PointF64 place, out bool isAtEnd)
    {
        _start ??= time;
        var part = duration <= TimeSpan.Zero ? 1 : Math.Clamp((time - _start.Value) / duration, 0, 1);
        isAtEnd = part >= 1;

        // It starts and ends slowly, as a hand does.
        var eased = part * part * (3 - (2 * part));
        place = isAtEnd ? to : new PointF64(from.X + ((to.X - from.X) * eased), from.Y + ((to.Y - from.Y) * eased));
        var isNew = time > _last;
        _last = time;
        return isNew && part > 0;
    }
}
