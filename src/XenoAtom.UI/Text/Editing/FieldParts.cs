// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Runtime.InteropServices;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Text;

/// <summary>Glyphs of a field, and where they are.</summary>
/// <param name="Layout">The glyphs.</param>
/// <param name="Start">The place of the first character in what is seen.</param>
/// <param name="X">The left edge of the glyphs.</param>
internal readonly record struct FieldSegment(ReusableTextLayout Layout, int Start, double X)
{
    /// <summary>Gets the part of a range that is in these glyphs, with their places.</summary>
    public TextRange Clip(TextRange range)
    {
        var length = Layout.Text.Length;
        return new TextRange(Math.Clamp(range.Start - Start, 0, length), Math.Clamp(range.End - Start, 0, length));
    }
}

/// <summary>
/// The glyphs of a field with a very long text, such as one that somebody has pasted by mistake. Only the parts near the caret have some, so a key costs the same in each text.
/// </summary>
/// <remarks>
/// <para>
/// A part ends near a multiple of <see cref="PartLength"/>, before a word when one begins there, so nobody has to remember anything about the others. The parts stand beside each other in
/// the direction of the first letter of the text. So a long run in the other direction is read part by part.
/// </para>
/// <para>
/// All places are counted from the start of one part, the base: the one with the caret, or the one at the end that is seen. A part far from it counts as wider than any, because nobody
/// knows its width, and nothing that is seen depends on it.
/// </para>
/// </remarks>
internal sealed class FieldParts(TextEditor editor)
{
    /// <summary>The length of a part. The last one is up to twice as long.</summary>
    internal const int PartLength = 1024;

    // How far from the base a part can be whose width is asked for.
    private const int MostBeside = 4;

    // Those on both sides of the base, the base and the first one.
    private const int MostParts = (2 * MostBeside) + 2;

    // How far before its place a part can end to keep a word whole.
    private const int LongestCut = 64;

    private const double FarWidth = 1e5;

    // Spaces, digits and signs. A long text of them is passed over quickly.
    private static readonly SearchValues<char> s_withoutDirection = SearchValues.Create([.. Enumerable.Range(' ', 0x5F).Select(static c => (char)c).Where(static c => !char.IsLetter(c))]);

    // In their order.
    private readonly List<Part> _parts = [];
    private readonly Stack<Part> _free = [];
    private readonly List<FieldSegment> _segments = [];
    private EditorLook _look;
    private TextLayoutOptions? _leftToRight;
    private TextLayoutOptions? _rightToLeft;
    private int _length;
    private int _base;

    // Counts the parts that were looked at since the last change.
    private int _lookedAt;

    /// <summary>Gets whether the line goes from right to left.</summary>
    public bool IsRightToLeft { get; private set; }

    /// <summary>Gets the first part. All fields need its height.</summary>
    public ReusableTextLayout First => GetPart(0).Layout;

    /// <summary>Gets how many characters got glyphs, for a test.</summary>
    internal long MadeCount { get; private set; }

    private int Count => Math.Max(1, _length / PartLength);

    /// <summary>Follows a change of what is seen. A part with the same characters as before keeps its glyphs.</summary>
    public void Refresh(in EditorLook look)
    {
        _length = editor.ShownLength;
        var isRightToLeft = FindDirection() == TextDirection.RightToLeft;
        if (look != _look || isRightToLeft != IsRightToLeft)
        {
            if (look != _look)
            {
                (_look, _leftToRight, _rightToLeft) = (look, null, null);
            }

            IsRightToLeft = isRightToLeft;
            Free(from: 0);
        }

        Free(from: Count);
        _base = Math.Min(_base, Count - 1);
        foreach (var part in _parts)
        {
            part.IsOld = true;
        }
    }

    /// <summary>Finds a place before a change of the text, so that what is there can stay where it is. It is asked for when the text has changed, and the parts have not.</summary>
    /// <param name="shownLength">The new length of what is seen.</param>
    /// <returns>The place, and where it was. It is <see langword="null"/> when nobody has looked at the parts since the change before.</returns>
    public (TextPosition Position, double X)? FindKept(int shownLength)
    {
        if (FindFresh(_base) is not { } part)
        {
            return null;
        }

        // The end of the letter before the change stays, in both directions. Without a part before the base, that is its start.
        var (index, x, place) = (part.Start, GetX(part, 0, 0), 0.0);
        for (var number = _base - 1; FindFresh(number) is { } before; number--)
        {
            place -= before.Width;
            var same = editor.CountSame(before.Start, before.Layout.Text, shownLength);
            (index, x) = (before.Start + same, GetX(before, place, same));
            if (same > 0)
            {
                break;
            }
        }

        index = Math.Min(index, shownLength);
        return (new TextPosition(index) { IsAfterPrevious = index > 0 }, x);

        double GetX(Part of, double at, int local) => of.Layout.GetCaret(new TextPosition(local) { IsAfterPrevious = local > 0 }).Left + GetLeft(of, at);
    }

    /// <summary>Counts all places from the part with a position from now on.</summary>
    /// <returns>Where the position is.</returns>
    public double MoveBase(TextPosition position)
    {
        _base = FindPart(position);
        return GetCaret(position).Left;
    }

    // ---- What is seen

    /// <summary>Finds where the text stands in a field.</summary>
    /// <param name="left">Where it was, as this has said it the last time.</param>
    /// <param name="room">The width of the field.</param>
    /// <param name="caret">What has to be seen. The text goes to the side as little as necessary. Without it, one end of the text is seen.</param>
    /// <param name="isAtRight">Whether the right end is seen without a caret, and a text that is not as wide as the field stands at the right.</param>
    /// <returns>Where the start of the base is, from the left edge of the field.</returns>
    public double Show(double left, double room, TextPosition? caret, bool isAtRight)
    {
        var place = 0.0;
        if (caret is { } position)
        {
            var moved = GetPlace(FindPart(position));
            left += IsRightToLeft ? -moved : moved;
            place = MoveBase(position);
        }
        else
        {
            _base = isAtRight == IsRightToLeft ? 0 : Count - 1;
        }

        // The ends are known only when the parts there are.
        while (true)
        {
            var lookedAt = _lookedAt;
            var (first, last) = (GetPlace(0), GetPlace(Count));
            var (start, end) = IsRightToLeft ? (-last, -first) : (first, last);
            var shown = caret is null || end - start <= room ? (isAtRight ? room - end : -start) : Math.Clamp(Math.Clamp(left, -place, room - place), room - end, -start);
            GetSegments(-shown, room - shown);
            if (lookedAt == _lookedAt)
            {
                return shown;
            }
        }
    }

    /// <summary>Gets the glyphs between two places.</summary>
    public ReadOnlySpan<FieldSegment> GetSegments(double left, double right)
    {
        var (from, to) = IsRightToLeft ? (-right, -left) : (left, right);
        var number = FindPart(from, out var place);
        _segments.Clear();
        do
        {
            var part = GetPart(number);
            _segments.Add(new FieldSegment(part.Layout, part.Start, GetLeft(part, place)));
            place += part.Width;
        }
        while (++number < Count && place < to && number <= _base + MostBeside);

        return CollectionsMarshal.AsSpan(_segments);
    }

    /// <summary>Gets a caret, without a width.</summary>
    public RectF64 GetCaret(TextPosition position)
    {
        var number = FindPart(position);
        var place = GetPlace(number);
        var part = GetPart(number);
        return part.Layout.GetCaret(ToLocal(part, position)).Offset(new SizeF64(GetLeft(part, place), 0));
    }

    /// <summary>Finds what is at a point.</summary>
    public (TextPosition Position, TextRange Character) HitTest(PointF64 point)
    {
        var part = GetPart(FindPart(IsRightToLeft ? -point.X : point.X, out var place));
        var hit = part.Layout.HitTest(new PointF64(point.X - GetLeft(part, place), point.Y));
        return (ToSeen(part, hit.Position), ToSeen(part, hit.Character));
    }

    // ---- Moves

    /// <summary>Gets the place one character to a side of the screen.</summary>
    public TextPosition GetPositionBeside(TextPosition position, bool toRight)
    {
        var part = GetPart(FindPart(position));
        var local = ToLocal(part, position);
        var next = Move(part, local);
        if (next.Index != local.Index || (next != local && part.Layout.GetCaret(next) != part.Layout.GetCaret(local)))
        {
            return ToSeen(part, next);
        }

        // The caret is at the edge between two parts, and the next one knows the character.
        if (FindBeside(part, isForward: toRight != IsRightToLeft) is not { } beside)
        {
            return position;
        }

        part = beside;
        var edge = part.Layout.HitTest(new PointF64(toRight ? -FarWidth : FarWidth, part.Layout.Height / 2)).Position;
        return ToSeen(part, Move(part, edge));

        TextPosition Move(Part part, TextPosition from) => toRight ? part.Layout.GetPositionRightOf(from) : part.Layout.GetPositionLeftOf(from);
    }

    /// <summary>Gets the word at a place, or what is between two words. It is never longer than a part.</summary>
    public TextRange GetWord(int index)
    {
        var part = GetPart(FindPart(new TextPosition(index)));
        return ToSeen(part, part.Layout.GetWord(index - part.Start));
    }

    /// <inheritdoc cref="WordMove.Find"/>
    public int FindWord(int index, bool isForward, bool stopsAtWordEnd)
    {
        var part = GetPart(FindPart(new TextPosition(index) { IsAfterPrevious = !isForward }));
        index -= part.Start;
        for (var i = 0; ; i++)
        {
            var words = new LayoutWords(part.Layout);
            var length = words.Text.Length;
            index = WordMove.Find(words, index, isForward, stopsAtWordEnd);

            // At the edge of a part the word can be the one in the next part, when it was not found here. Many spaces are not worth more than some parts.
            if (index != (isForward ? length : 0) || i == MostBeside
                || ((!isForward || stopsAtWordEnd) && WordMove.IsWord(words.Text, words.GetWord(isForward ? length - 1 : 0), stopsAtWordEnd))
                || FindBeside(part, isForward) is not { } next)
            {
                return part.Start + index;
            }

            part = next;
            index = isForward ? 0 : part.Length;
            words = new LayoutWords(part.Layout);
            if (isForward && !stopsAtWordEnd && WordMove.IsWord(words.Text, words.GetWord(0), stopsAtWordEnd))
            {
                return part.Start;
            }
        }
    }

    // ---- Parts

    /// <summary>Finds the part of a caret. It is never an empty one.</summary>
    private int FindPart(TextPosition position)
    {
        // A part begins a bit before its multiple.
        var (index, count) = (position.Index, Count);
        var number = Math.Min(index / PartLength, count - 1);
        while (number + 1 < count && index >= GetStart(number + 1))
        {
            number++;
        }

        while (number > 0 && position.IsAfterPrevious && index == GetStart(number))
        {
            number--;
        }

        return number;
    }

    /// <summary>Gets the next part with characters. Behind a character that is longer than a part, there is an empty one.</summary>
    private Part? FindBeside(Part part, bool isForward)
    {
        for (var number = part.Number + (isForward ? 1 : -1); number >= 0 && number < Count; number += isForward ? 1 : -1)
        {
            if (GetStart(number) != GetStart(number + 1))
            {
                return GetPart(number);
            }
        }

        return null;
    }

    /// <summary>Gets a part, if its glyphs are those of the last text that somebody has looked at.</summary>
    private Part? FindFresh(int number)
    {
        foreach (var part in _parts)
        {
            if (part.Number == number)
            {
                return part.IsOld ? null : part;
            }
        }

        return null;
    }

    /// <summary>Finds the direction of the first letter that has one. It is nearly always in the first part.</summary>
    private TextDirection FindDirection()
    {
        using var buffer = new PooledBuffer<char>(PartLength);
        for (var start = 0; start < _length && !editor.IsSecret;)
        {
            var text = buffer.Span[..Math.Min(PartLength, _length - start)];
            editor.CopySeen(start, text);

            // The second half of a pair belongs to the first one.
            text = text.Length > 1 && char.IsHighSurrogate(text[^1]) ? text[..^1] : text;
            start += text.Length;
            if (text.IndexOfAnyExcept(s_withoutDirection) is >= 0 and var first && TextAnalysis.GetDirection(text[first..]) is not TextDirection.Automatic and var direction)
            {
                return direction;
            }
        }

        return TextDirection.LeftToRight;
    }

    /// <summary>Finds the part at a distance from the start of the base, in the direction of the line.</summary>
    /// <param name="distance">The distance.</param>
    /// <param name="place">Where the part begins.</param>
    private int FindPart(double distance, out double place)
    {
        var number = _base;
        place = 0;
        while (distance < place && number > Math.Max(0, _base - MostBeside))
        {
            place -= GetPart(--number).Width;
        }

        while (number + 1 < Count && number < _base + MostBeside && GetPart(number).Width is var width && distance >= place + width)
        {
            place += width;
            number++;
        }

        return number;
    }

    /// <summary>Gets where a part begins, from the start of the base and in the direction of the line.</summary>
    private double GetPlace(int number)
    {
        if (Math.Abs(number - _base) > MostBeside)
        {
            return (number - _base) * FarWidth;
        }

        var place = 0.0;
        for (var i = _base; i < number; i++)
        {
            place += GetPart(i).Width;
        }

        for (var i = number; i < _base; i++)
        {
            place -= GetPart(i).Width;
        }

        return place;
    }

    /// <summary>Gets the left edge of the glyphs of a part that begins at a place.</summary>
    private double GetLeft(Part part, double place) => (IsRightToLeft ? -place - part.Width : place) - part.Left;

    private static TextPosition ToLocal(Part part, TextPosition seen) => seen with { Index = seen.Index - part.Start };

    /// <summary>Gets the place in the text of a place in a part. At an edge it says on which side it is, because text in the other direction can stand there.</summary>
    private TextPosition ToSeen(Part part, TextPosition local) => new(local.Index + part.Start)
    {
        IsAfterPrevious = local.Index > 0 && (local.IsAfterPrevious || (local.Index == part.Length && part.Number + 1 < Count)),
    };

    private static TextRange ToSeen(Part part, TextRange local) => new(local.Start + part.Start, local.End + part.Start);

    private Part GetPart(int number)
    {
        var place = 0;
        while (place < _parts.Count && _parts[place].Number < number)
        {
            place++;
        }

        Part part;
        if (place < _parts.Count && _parts[place].Number == number)
        {
            part = _parts[place];
            if (!part.IsOld)
            {
                return part;
            }
        }
        else
        {
            part = _free.TryPop(out var free) ? free : new Part();
            part.Number = number;
            _parts.Insert(place, part);
            if (_parts.Count > MostParts)
            {
                // The first one is asked for with each change, so it stays.
                var last = _parts.Count - 1;
                Free(place != last && (place == 1 || _parts[last].Number - _base >= _base - _parts[1].Number) ? last : 1, 1);
            }
        }

        part.IsOld = false;
        _lookedAt++;
        part.Start = GetStart(number);
        part.Length = GetStart(number + 1) - part.Start;
        using var buffer = new PooledBuffer<char>(part.Length);
        var text = buffer.Span[..part.Length];
        editor.CopySeen(part.Start, text);
        if (part.HasGlyphs && text.SequenceEqual(part.Layout.Text))
        {
            return part;
        }

        var layout = part.Layout;
        _look.Texts.BuildEdited(text, _look.Style, GetOptions(), layout);
        part.HasGlyphs = true;
        MadeCount += part.Length;

        // The width of a layout does not count the spaces at its end, and here the next part follows.
        var end = layout.GetCaret(new TextPosition(part.Length) { IsAfterPrevious = true }).Left;
        part.Left = Math.Min(0, end);
        part.Width = Math.Max(layout.Width, end) - part.Left;
        return part;
    }

    private TextLayoutOptions GetOptions()
    {
        ref var options = ref IsRightToLeft ? ref _rightToLeft : ref _leftToRight;
        return options ??= _look.Texts.GetOptions(_look.Style, _look.MaxWidth, default) with { Direction = IsRightToLeft ? TextDirection.RightToLeft : TextDirection.LeftToRight };
    }

    /// <summary>Gets where a part begins. It cuts a word only when that is very long, and never a character. So a part is empty when a character is longer than it.</summary>
    private int GetStart(int number)
    {
        if (number == 0 || number >= Count)
        {
            return number == 0 ? 0 : _length;
        }

        var end = number * PartLength;
        if (editor.IsSecret)
        {
            return end;
        }

        var seen = new SeenText(editor, _length);
        Span<char> near = stackalloc char[LongestCut + 1];
        editor.CopySeen(end - LongestCut, near);
        for (var i = LongestCut; i > 0; i--)
        {
            // All spaces before a word stay together, as what is between two words. A line break is a space and a sign without a width.
            var word = end - LongestCut + i;
            if (near[i] is not (' ' or TextEditor.LineBreakRest) && near[i - 1] is (' ' or TextEditor.LineBreakRest) && TextCharacters.FindStart(seen, word) == word)
            {
                return word;
            }
        }

        return TextCharacters.FindStart(seen, end);
    }

    /// <summary>Forgets the parts from a number on.</summary>
    private void Free(int from)
    {
        var index = 0;
        while (index < _parts.Count && _parts[index].Number < from)
        {
            index++;
        }

        Free(index, _parts.Count - index);
    }

    private void Free(int index, int count)
    {
        foreach (var part in CollectionsMarshal.AsSpan(_parts).Slice(index, count))
        {
            part.HasGlyphs = false;
            _free.Push(part);
        }

        _parts.RemoveRange(index, count);
    }

    private sealed class Part
    {
        public ReusableTextLayout Layout { get; } = new();

        public int Number { get; set; }

        /// <summary>Gets or sets where it begins in what is seen.</summary>
        public int Start { get; set; }

        public int Length { get; set; }

        /// <summary>Gets or sets where it begins at the left in its glyphs. It is negative when a line from right to left ends with spaces.</summary>
        public double Left { get; set; }

        public double Width { get; set; }

        /// <summary>Gets or sets whether the text has changed since it was looked at.</summary>
        public bool IsOld { get; set; }

        /// <summary>Gets or sets whether the glyphs are those of the look of now.</summary>
        public bool HasGlyphs { get; set; }
    }

    /// <summary>What is seen, for a question about a few of its characters.</summary>
    private readonly struct SeenText(TextEditor editor, int length) : ICharacterSource
    {
        public int Length => length;

        public void CopyTo(int start, Span<char> destination) => editor.CopySeen(start, destination);
    }
}
