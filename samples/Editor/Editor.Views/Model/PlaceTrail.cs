// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Editor.Model;

/// <summary>A place in a text.</summary>
/// <param name="Text">The open text, or <see langword="null"/> when it was closed.</param>
/// <param name="Path">The path of its file, or <see langword="null"/> for a text without one.</param>
/// <param name="Line">The line, from 1.</param>
/// <param name="Column">The character in it, from 1.</param>
public sealed record TextPlace(OpenText? Text, string? Path, int Line, int Column)
{
    internal bool IsSameFile(TextPlace other) => Text is not null && Text == other.Text || Path is not null && Path == other.Path;
}

/// <summary>Remembers where somebody was, so that a look at another place has a way back.</summary>
/// <param name="time">The clock.</param>
public sealed class PlaceTrail(TimeProvider time)
{
    private const int MostPlaces = 50;

    // Whoever moves by some lines is still at the same place.
    private const int SamePlace = 10;

    // A place that somebody only runs through, such as the first line of a file that opens at another one, is none to come back to.
    private static readonly TimeSpan s_shortest = TimeSpan.FromMilliseconds(500);

    private readonly List<TextPlace> _back = [];
    private readonly List<TextPlace> _forward = [];
    private TextPlace? _current;
    private long _since;

    /// <summary>Gets how many places are behind.</summary>
    public int BackCount => _back.Count;

    /// <summary>Gets how many places come after one that somebody has gone back to.</summary>
    public int ForwardCount => _forward.Count;

    /// <summary>Tells where somebody is now.</summary>
    /// <param name="place">The place.</param>
    public void Visit(TextPlace place)
    {
        if (_current is { } last && !(last.IsSameFile(place) && Math.Abs(last.Line - place.Line) < SamePlace))
        {
            if (time.GetElapsedTime(_since) >= s_shortest)
            {
                Push(_back, last);
                _forward.Clear();
            }

            _since = time.GetTimestamp();
        }
        else if (_current is null)
        {
            _since = time.GetTimestamp();
        }

        _current = place;
    }

    /// <summary>Goes back.</summary>
    /// <returns>The place, or <see langword="null"/> when there is none.</returns>
    public TextPlace? GoBack() => Go(_back, _forward);

    /// <summary>Goes forward again.</summary>
    /// <returns>The place, or <see langword="null"/> when there is none.</returns>
    public TextPlace? GoForward() => Go(_forward, _back);

    /// <summary>A text was closed. Its places stay when it has a file.</summary>
    /// <param name="text">The text.</param>
    public void Close(OpenText text)
    {
        foreach (var places in (ReadOnlySpan<List<TextPlace>>)[_back, _forward])
        {
            for (var i = places.Count - 1; i >= 0; i--)
            {
                if (places[i].Text == text)
                {
                    if (text.Path is { } path)
                    {
                        places[i] = places[i] with { Text = null, Path = path };
                    }
                    else
                    {
                        places.RemoveAt(i);
                    }
                }
            }
        }

        if (_current?.Text == text)
        {
            _current = text.Path is { } path ? _current with { Text = null, Path = path } : null;
        }
    }

    private TextPlace? Go(List<TextPlace> from, List<TextPlace> to)
    {
        if (from.Count == 0)
        {
            return null;
        }

        if (_current is { } current)
        {
            Push(to, current);
        }

        _current = from[^1];
        _since = time.GetTimestamp();
        from.RemoveAt(from.Count - 1);
        return _current;
    }

    private static void Push(List<TextPlace> places, TextPlace place)
    {
        if (places.Count == MostPlaces)
        {
            places.RemoveAt(0);
        }

        places.Add(place);
    }
}
