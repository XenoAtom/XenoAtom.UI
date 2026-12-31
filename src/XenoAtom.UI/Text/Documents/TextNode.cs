// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace XenoAtom.UI.Text;

/// <summary>
/// A node of the text of a <see cref="TextDocument"/>: a B+ tree whose leaves have pieces of chunks. Each entry knows how many characters and line breaks are below it, so a place and a line are
/// found in a few steps.
/// </summary>
/// <remarks>
/// Snapshots and the steps of undo share the nodes. A change copies those between the root and the place, except the ones that the same <see cref="Owner"/> has made: nobody else has these yet.
/// An empty text has no node.
/// </remarks>
internal sealed class TextNode
{
    internal const int MaxCount = 16;
    internal const int MinCount = MaxCount / 2;

    private readonly TextEntry[] _entries = new TextEntry[MaxCount];
    private int _count;

    private TextNode(int level, long owner) => (Level, Owner) = (level, owner);

    /// <summary>Gets how many levels are below it. A leaf has 0.</summary>
    public int Level { get; }

    /// <summary>Gets the number of the edit that can still change it.</summary>
    public long Owner { get; }

    public ReadOnlySpan<TextEntry> Entries => _entries.AsSpan(0, _count);

    public int Length { get; private set; }

    public int Breaks { get; private set; }

    public TextEdges Edges { get; private set; }

    // ---- To read. An empty text is null, and the callers of these have looked at the numbers that they give.

    public static int GetLength(TextNode? root) => root?.Length ?? 0;

    public static int GetLineCount(TextNode? root) => (root?.Breaks ?? 0) + 1;

    public static void VerifyRange(TextNode? root, int start, int length)
    {
        var textLength = GetLength(root);
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(start, textLength);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, textLength - start);
    }

    /// <summary>Gets a part of the text.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The part is not in the text.</exception>
    public static string GetText(TextNode? root, int start, int length)
    {
        VerifyRange(root, start, length);
        return length == 0 ? "" : string.Create(length, (Root: root!, Start: start), static (destination, from) => CopyTo(from.Root, from.Start, destination));
    }

    /// <summary>Gets where a line is.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such line.</exception>
    public static DocumentLine GetLine(TextNode? root, int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)GetLineCount(root), nameof(index));
        if (root is null)
        {
            return default;
        }

        var start = GetLineStart(root, index);
        if (index == root.Breaks)
        {
            return new DocumentLine(index, start, root.Length - start, 0);
        }

        var next = GetLineStart(root, index + 1);
        var breakLength = next - start > 1 && GetCharacter(root, next - 1) == '\n' && GetCharacter(root, next - 2) == '\r' ? 2 : 1;
        return new DocumentLine(index, start, next - start - breakLength, breakLength);
    }

    public static char GetCharacter(TextNode node, int index)
    {
        while (true)
        {
            foreach (ref readonly var entry in node.Entries)
            {
                if (index < entry.Length)
                {
                    if (node.Level == 0)
                    {
                        return entry.Chunk[entry.Start + index];
                    }

                    node = entry.Node;
                    break;
                }

                index -= entry.Length;
            }
        }
    }

    public static void CopyTo(TextNode node, int start, Span<char> destination)
    {
        foreach (ref readonly var entry in node.Entries)
        {
            if (destination.IsEmpty)
            {
                return;
            }

            if (start >= entry.Length)
            {
                start -= entry.Length;
                continue;
            }

            var length = Math.Min(entry.Length - start, destination.Length);
            if (node.Level == 0)
            {
                entry.Chunk.CopyTo(entry.Start + start, destination[..length]);
            }
            else
            {
                CopyTo(entry.Node, start, destination[..length]);
            }

            destination = destination[length..];
            start = 0;
        }
    }

    /// <summary>Gets the line of a place. Between <c>\r</c> and <c>\n</c> the line has not ended.</summary>
    public static int GetLineIndex(TextNode root, int position)
    {
        var (node, rest) = (root, position);
        var (length, breaks, edges) = (0, 0, TextEdges.None);
        while (rest > 0)
        {
            foreach (ref readonly var entry in node.Entries)
            {
                if (rest >= entry.Length)
                {
                    TextEntry.Add(ref length, ref breaks, ref edges, entry);
                    rest -= entry.Length;
                    if (rest == 0)
                    {
                        break;
                    }
                }
                else if (node.Level > 0)
                {
                    node = entry.Node;
                    break;
                }
                else
                {
                    TextEntry.Add(ref length, ref breaks, ref edges, entry.Chunk.GetEntry(entry.Start, rest));
                    rest = 0;
                    break;
                }
            }
        }

        return breaks - ((edges & TextEdges.EndsWithReturn) != 0 && position < root.Length && GetCharacter(root, position) == '\n' ? 1 : 0);
    }

    /// <summary>Gets where a line begins.</summary>
    /// <param name="root">The text.</param>
    /// <param name="line">The line, from 0 to the number of line breaks.</param>
    public static int GetLineStart(TextNode root, int line)
    {
        if (line == 0)
        {
            return 0;
        }

        var node = root;
        var (length, breaks, edges) = (0, 0, TextEdges.None);
        while (true)
        {
            foreach (ref readonly var entry in node.Entries)
            {
                // The \n of a line break that is over two pieces counts in the second one too.
                var isJoined = (edges & TextEdges.EndsWithReturn) != 0 && (entry.Edges & TextEdges.StartsWithLineFeed) != 0;
                var before = breaks - (isJoined ? 1 : 0);
                if (before + entry.Breaks < line)
                {
                    TextEntry.Add(ref length, ref breaks, ref edges, entry);
                    continue;
                }

                if (node.Level > 0)
                {
                    node = entry.Node;
                    break;
                }

                var start = length + entry.Chunk.FindBreakEnd(entry.Start, entry.Length, line - before);
                return start + (start < root.Length && GetCharacter(root, start - 1) == '\r' && GetCharacter(root, start) == '\n' ? 1 : 0);
            }
        }
    }

    // ---- To change

    /// <summary>Makes a tree of pieces.</summary>
    public static TextNode? Create(ReadOnlySpan<TextEntry> pieces, long owner)
    {
        TextNode? root = null;
        while (!pieces.IsEmpty)
        {
            var count = Math.Min(MaxCount, pieces.Length);
            root = Concat(root, CreateNode(level: 0, pieces[..count], owner), owner);
            pieces = pieces[count..];
        }

        return root;
    }

    /// <summary>Puts pieces into the place of a part of the text.</summary>
    public static TextNode? Replace(TextNode? root, int start, int length, ReadOnlySpan<TextEntry> pieces, long owner)
    {
        if (root is not null && pieces.Length <= 1 && TryReplaceInPiece(ref root, start, length, pieces.IsEmpty ? default : pieces[0], owner))
        {
            return root;
        }

        var (left, rest) = Split(root, start, owner);
        var (_, right) = Split(rest, length, owner);
        return Concat(Concat(left, Create(pieces, owner), owner), right, owner);
    }

    /// <summary>
    /// Does what a key does: it changes one piece, and the numbers above it. When the nodes are of this owner, it allocates only what a full leaf needs that becomes two. It does nothing when
    /// the leaf would have too few pieces.
    /// </summary>
    private static bool TryReplaceInPiece(ref TextNode root, int start, int length, in TextEntry added, long owner)
    {
        var (node, place) = (root, start);
        while (true)
        {
            var index = node.Find(ref place, isAtEnd: length == 0);
            ref readonly var entry = ref node._entries[index];
            if (place + length > entry.Length)
            {
                return false;
            }

            if (node.Level > 0)
            {
                node = entry.Node;
                continue;
            }

            var count = (place > 0 ? 1 : 0) + (added.Length > 0 && !GoesOn(entry, place, added) ? 1 : 0) + (entry.Length > place + length ? 1 : 0);
            var newCount = node._count - 1 + count;
            if (newCount < (node == root ? 1 : MinCount))
            {
                return false;
            }

            break;
        }

        root = root.ReplaceInPiece(start, length, added, owner, out var second);
        root = second is null ? root : CreateNode(root.Level + 1, [root.ToEntry(), second.ToEntry()], owner);
        return true;
    }

    // A node that is full becomes two. The second one comes after the one that is returned.
    private TextNode ReplaceInPiece(int place, int length, in TextEntry added, long owner, out TextNode? second)
    {
        var node = Owner == owner ? this : CreateNode(Level, Entries, owner);
        var index = node.Find(ref place, isAtEnd: length == 0);
        ref var entry = ref node._entries[index];
        if (Level > 0)
        {
            entry = entry.Node.ReplaceInPiece(place, length, added, owner, out var inner).ToEntry();
            second = inner is null ? null : node.PutOrSplit(index + 1, 0, [inner.ToEntry()]);
        }
        else
        {
            var (old, count) = (entry, 0);
            Span<TextEntry> pieces = [default, default, default];
            if (GoesOn(old, place, added))
            {
                pieces[count++] = Join(old, added);
            }
            else
            {
                if (place > 0)
                {
                    pieces[count++] = place == old.Length ? old : old.Chunk.GetEntry(old.Start, place);
                }

                if (added.Length > 0)
                {
                    pieces[count++] = added;
                }
            }

            var after = old.Length - place - length;
            if (after > 0)
            {
                pieces[count++] = after == old.Length ? old : old.Chunk.GetEntry(old.Start + old.Length - after, after);
            }

            second = node.PutOrSplit(index, 1, pieces[..count]);
        }

        node.Sum();
        return node;
    }

    /// <summary>Gets whether a new text was written directly behind a piece, as the next letter of a word is.</summary>
    private static bool GoesOn(in TextEntry entry, int place, in TextEntry added)
        => place == entry.Length && added.Length > 0 && ReferenceEquals(added.Item, entry.Item) && added.Start == entry.Start + place;

    /// <summary>Gets two pieces that are beside each other in their chunk as one.</summary>
    private static TextEntry Join(in TextEntry first, in TextEntry second)
    {
        var (length, breaks, edges) = (first.Length, first.Breaks, first.Edges);
        TextEntry.Add(ref length, ref breaks, ref edges, second);
        return new TextEntry(first.Item, first.Start, length, breaks, edges);
    }

    /// <summary>Finds the entry in which a place is.</summary>
    /// <param name="place">The place, and then the one in the entry.</param>
    /// <param name="isAtEnd">Whether a place between two entries is the end of the first one, and not the start of the second one.</param>
    private int Find(ref int place, bool isAtEnd)
    {
        var index = 0;
        while (index < _count - 1 && place >= _entries[index].Length + (isAtEnd ? 1 : 0))
        {
            place -= _entries[index++].Length;
        }

        return index;
    }

    /// <summary>Makes two texts of one.</summary>
    public static (TextNode? Left, TextNode? Right) Split(TextNode? node, int position, long owner)
    {
        if (node is null || position <= 0)
        {
            return (null, node);
        }

        if (position >= node.Length)
        {
            return (node, null);
        }

        var place = position;
        var index = node.Find(ref place, isAtEnd: true);
        ref readonly var entry = ref node._entries[index];
        var before = node.Entries[..index];
        var after = node.Entries[(index + 1)..];
        if (node.Level == 0)
        {
            Span<TextEntry> pieces = new TextEntry[MaxCount];
            before.CopyTo(pieces);
            pieces[index] = place == entry.Length ? entry : entry.Chunk.GetEntry(entry.Start, place);
            var left = CreateNode(level: 0, pieces[..(index + 1)], owner);
            if (place == entry.Length)
            {
                return (left, CreateNode(level: 0, after, owner));
            }

            pieces[0] = entry.Chunk.GetEntry(entry.Start + place, entry.Length - place);
            after.CopyTo(pieces[1..]);
            return (left, CreateNode(level: 0, pieces[..(after.Length + 1)], owner));
        }

        var (inner, outer) = Split(entry.Node, place, owner);
        return (Concat(CreateTree(node.Level, before, owner), inner, owner), Concat(outer, CreateTree(node.Level, after, owner), owner));
    }

    /// <summary>Makes one text of two.</summary>
    public static TextNode? Concat(TextNode? left, TextNode? right, long owner)
    {
        if (left is null || right is null)
        {
            return left ?? right;
        }

        if (left.Level == right.Level)
        {
            return CreateTree(left.Level, left.Entries, right.Entries, owner, left, right);
        }

        if (left.Level > right.Level)
        {
            var joined = Concat(left._entries[left._count - 1].Node, right, owner)!;
            return joined.Level == left.Level
                ? CreateTree(left.Level, left.Entries[..^1], joined.Entries, owner, null, null)
                : CreateTree(left.Level, left.Entries[..^1], [joined.ToEntry()], owner, null, null);
        }
        else
        {
            var joined = Concat(left, right._entries[0].Node, owner)!;
            return joined.Level == right.Level
                ? CreateTree(right.Level, joined.Entries, right.Entries[1..], owner, null, null)
                : CreateTree(right.Level, [joined.ToEntry()], right.Entries[1..], owner, null, null);
        }
    }

    /// <summary>Makes a node of some nodes. One alone needs none above it.</summary>
    private static TextNode? CreateTree(int level, ReadOnlySpan<TextEntry> entries, long owner)
        => entries.IsEmpty ? null : level > 0 && entries.Length == 1 ? entries[0].Node : CreateNode(level, entries, owner);

    /// <summary>Makes a node of two rows of entries, or two nodes with one above them when there are too many.</summary>
    /// <param name="level">The level of the entries.</param>
    /// <param name="first">The first ones.</param>
    /// <param name="second">Those that come after them.</param>
    /// <param name="owner">Who makes it.</param>
    /// <param name="left">A node that has all of the first ones, or <see langword="null"/>.</param>
    /// <param name="right">A node that has all of the second ones, or <see langword="null"/>.</param>
    private static TextNode CreateTree(int level, ReadOnlySpan<TextEntry> first, ReadOnlySpan<TextEntry> second, long owner, TextNode? left, TextNode? right)
    {
        var count = first.Length + second.Length;
        if (count > MaxCount && left is { _count: >= MinCount } && right is { _count: >= MinCount })
        {
            return CreateNode(level + 1, [left.ToEntry(), right.ToEntry()], owner);
        }

        Span<TextEntry> all = new TextEntry[count];
        first.CopyTo(all);
        second.CopyTo(all[first.Length..]);
        if (count <= MaxCount)
        {
            return CreateNode(level, all, owner);
        }

        var half = count / 2;
        return CreateNode(level + 1, [CreateNode(level, all[..half], owner).ToEntry(), CreateNode(level, all[half..], owner).ToEntry()], owner);
    }

    private static TextNode CreateNode(int level, ReadOnlySpan<TextEntry> entries, long owner)
    {
        var node = new TextNode(level, owner);
        entries.CopyTo(node._entries);
        node._count = entries.Length;
        node.Sum();
        return node;
    }

    private TextEntry ToEntry() => new(this, 0, Length, Breaks, Edges);

    private void Put(int index, int count, ReadOnlySpan<TextEntry> entries)
    {
        var after = _entries.AsSpan(index + count, _count - index - count);
        after.CopyTo(_entries.AsSpan(index + entries.Length));
        entries.CopyTo(_entries.AsSpan(index));
        var old = _count;
        _count += entries.Length - count;
        if (_count < old)
        {
            // Nobody needs these chunks because of this node.
            _entries.AsSpan(_count, old - _count).Clear();
        }
    }

    /// <summary>Does the same as <see cref="Put"/>, also when there is no room for all: then it gives the second half to a new node.</summary>
    /// <returns>The new node, which comes after this one, or <see langword="null"/>.</returns>
    private TextNode? PutOrSplit(int index, int count, ReadOnlySpan<TextEntry> entries)
    {
        var newCount = _count - count + entries.Length;
        if (newCount <= MaxCount)
        {
            Put(index, count, entries);
            return null;
        }

        var row = new EntryRow();
        var all = ((Span<TextEntry>)row)[..newCount];
        Entries[..index].CopyTo(all);
        entries.CopyTo(all[index..]);
        Entries[(index + count)..].CopyTo(all[(index + entries.Length)..]);
        var half = newCount / 2;
        Put(0, _count, all[..half]);
        return CreateNode(Level, all[half..], Owner);
    }

    private void Sum()
    {
        var (length, breaks, edges) = (0, 0, TextEdges.None);
        foreach (ref readonly var entry in Entries)
        {
            TextEntry.Add(ref length, ref breaks, ref edges, entry);
        }

        (Length, Breaks, Edges) = (length, breaks, edges);
    }

    /// <summary>For a test: fails when the tree is not as it should be.</summary>
    internal void Verify(bool isRoot = true)
    {
        if (_count > MaxCount || _count < (!isRoot ? MinCount : Level > 0 ? 2 : 1))
        {
            throw new InvalidOperationException($"A node of level {Level} has {_count} entries.");
        }

        var (length, breaks, edges) = (Length, Breaks, Edges);
        foreach (ref readonly var entry in Entries)
        {
            if (entry.Length <= 0)
            {
                throw new InvalidOperationException("An entry has no text.");
            }

            if (Level > 0)
            {
                if (entry.Node.Level != Level - 1)
                {
                    throw new InvalidOperationException("The leaves are not on one level.");
                }

                entry.Node.Verify(isRoot: false);
                if (entry != entry.Node.ToEntry())
                {
                    throw new InvalidOperationException("An entry does not know its node.");
                }
            }
            else if (entry != entry.Chunk.GetEntry(entry.Start, entry.Length))
            {
                throw new InvalidOperationException("A piece does not know its text.");
            }
        }

        Sum();
        if ((length, breaks, edges) != (Length, Breaks, Edges))
        {
            throw new InvalidOperationException("The numbers of a node are old.");
        }
    }

    // The entries of a full node and the most that one change adds.
    [InlineArray(MaxCount + 2)]
    private struct EntryRow
    {
        private TextEntry _first;
    }
}
