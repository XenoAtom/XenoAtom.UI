// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>
/// The rows or the columns of a grid of cells: how many there are, how large each one is, and which are hidden. It belongs to the document of the app, which keeps the sizes with its
/// data. Several grids can show the same one.
/// </summary>
/// <remarks>
/// <para>Only lines that differ from their neighbors need memory, so a million rows of one size need none. Each question takes a fraction of a microsecond, also with very many sizes.</para>
/// <para>When the app inserts or removes lines, everything that counts them follows: merged cells, the selection, and where the grid is scrolled to. Your data has to do the same in the same handler.</para>
/// <para>It can be filled on any thread until a grid shows it. Then it belongs to the UI thread of this grid. A run that reads from it runs again when something changes.</para>
/// </remarks>
/// <example>
/// <code>
/// var rows = new CellAxis(1_000_000, 24);
/// var columns = new CellAxis(1_000, 90);
/// columns.SetSize(0, 1, 200);
/// rows.Hide(10, 5);
/// </code>
/// </example>
public sealed partial class CellAxis
{
    // So many changes are kept for those who follow. Who has missed more looks at everything again.
    private const int KeptChanges = 256;

    private const int None = -1;

    // Changes with each write. Nobody owns it before a run reads it.
    private readonly State<long> _version = new(0);

    private readonly List<CellAxisChange> _changes = [];

    // Merged cells must miss no change, however long nobody asks for them. They do not live longer because of this.
    private readonly List<WeakReference<ICellAxisFollower>> _followers = [];

    // A balanced tree of runs, in the order of the lines. Which node is above is decided by chance, so it stays balanced whatever happens.
    private Node[] _nodes = new Node[1];
    private int _count;
    private int _free = None;
    private int _root = None;
    private uint _random = 0x9E3779B9;
    private double _defaultSize;

    /// <summary>Creates rows or columns.</summary>
    /// <param name="count">How many there are.</param>
    /// <param name="defaultSize">The height of a row or the width of a column, for all that have no own size.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative or the largest number, or <paramref name="defaultSize"/> is not a positive, finite number.</exception>
    public CellAxis(int count, double defaultSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfEqual(count, int.MaxValue);
        ThrowIfNoSize(defaultSize);
        _defaultSize = defaultSize;
        _root = count > 0 ? Create(new CellAxisRun(count, 0)) : None;
    }

    /// <summary>Gets how many rows or columns there are.</summary>
    public int Count
    {
        get
        {
            Watch();
            return PeekCount;
        }
    }

    /// <summary>Gets or sets the size of all lines that have no own one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a positive, finite number.</exception>
    /// <exception cref="InvalidOperationException">A grid on another thread shows it.</exception>
    public double DefaultSize
    {
        get
        {
            Watch();
            return _defaultSize;
        }

        set
        {
            _version.VerifyAccess();
            ThrowIfNoSize(value);
            if (value != _defaultSize)
            {
                _defaultSize = value;
                Changed(new CellAxisChange(CellAxisChangeKind.Size, 0, PeekCount));
            }
        }
    }

    /// <summary>Gets how many lines are not hidden.</summary>
    internal int VisibleCount
    {
        get
        {
            Watch();
            return _root == None ? 0 : _nodes[_root].AllVisible;
        }
    }

    /// <summary>Gets the size of all lines together.</summary>
    internal double Length => GetStart(Count);

    /// <summary>Gets the number of runs. For tests.</summary>
    internal int RunCount
    {
        get
        {
            var count = 0;
            Visit(_root, (in _) => count++);
            return count;
        }
    }

    private int PeekCount => _root == None ? 0 : _nodes[_root].All;

    /// <summary>Gets the size of a line, also while it is hidden.</summary>
    /// <param name="index">The line.</param>
    /// <returns>The size.</returns>
    /// <exception cref="ArgumentOutOfRangeException">There is no such line.</exception>
    public double GetSize(int index)
    {
        Watch();
        return _nodes[FindNode(index)].Run.Size is not 0 and var size ? size : _defaultSize;
    }

    /// <summary>Gets whether a line has a size of its own, and not the <see cref="DefaultSize"/>.</summary>
    /// <param name="index">The line.</param>
    /// <returns>Whether it has one.</returns>
    /// <exception cref="ArgumentOutOfRangeException">There is no such line.</exception>
    public bool HasOwnSize(int index)
    {
        Watch();
        return _nodes[FindNode(index)].Run.Size != 0;
    }

    /// <summary>Gives lines a size of their own. They keep it when the <see cref="DefaultSize"/> changes.</summary>
    /// <param name="first">The first line.</param>
    /// <param name="count">How many.</param>
    /// <param name="size">The size.</param>
    /// <exception cref="ArgumentOutOfRangeException">Not all of these lines exist, or the size is not a positive, finite number. To let a line disappear, use <see cref="Hide"/>.</exception>
    /// <exception cref="InvalidOperationException">A grid on another thread shows it.</exception>
    public void SetSize(int first, int count, double size)
    {
        ThrowIfNoSize(size);
        Update(first, count, run => run with { Size = size });
    }

    /// <summary>Gives lines the <see cref="DefaultSize"/> again.</summary>
    /// <param name="first">The first line.</param>
    /// <param name="count">How many.</param>
    /// <exception cref="ArgumentOutOfRangeException">Not all of these lines exist.</exception>
    /// <exception cref="InvalidOperationException">A grid on another thread shows it.</exception>
    public void ResetSize(int first, int count) => Update(first, count, static run => run with { Size = 0 });

    /// <summary>Gets whether a line is hidden, by <see cref="Hide"/> or in a closed group of the <see cref="Outlines"/>.</summary>
    /// <param name="index">The line.</param>
    /// <returns>Whether it is.</returns>
    /// <exception cref="ArgumentOutOfRangeException">There is no such line.</exception>
    public bool IsHidden(int index)
    {
        Watch();
        return !_nodes[FindNode(index)].Run.IsVisible;
    }

    /// <summary>Hides lines. They keep their size.</summary>
    /// <param name="first">The first line.</param>
    /// <param name="count">How many.</param>
    /// <exception cref="ArgumentOutOfRangeException">Not all of these lines exist.</exception>
    /// <exception cref="InvalidOperationException">A grid on another thread shows it.</exception>
    public void Hide(int first, int count) => Update(first, count, static run => run with { IsHidden = true });

    /// <summary>Shows lines again that <see cref="Hide"/> has hidden. Those in a closed group stay hidden until it is open.</summary>
    /// <param name="first">The first line.</param>
    /// <param name="count">How many.</param>
    /// <exception cref="ArgumentOutOfRangeException">Not all of these lines exist.</exception>
    /// <exception cref="InvalidOperationException">A grid on another thread shows it.</exception>
    public void Show(int first, int count) => Update(first, count, static run => run with { IsHidden = false });

    /// <summary>Gets where a line begins. A hidden one is where the next visible one is.</summary>
    /// <param name="index">The line, or <see cref="Count"/> for the end of the last one.</param>
    /// <returns>The distance from the start of the first line.</returns>
    /// <exception cref="ArgumentOutOfRangeException">There is no such line.</exception>
    public double GetStart(int index)
    {
        Watch();
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, PeekCount);
        var (start, node) = (0d, _root);
        while (node != None)
        {
            ref readonly var at = ref _nodes[node];
            var before = at.Left == None ? 0 : _nodes[at.Left].All;
            if (index < before)
            {
                node = at.Left;
                continue;
            }

            index -= before;
            start += GetLength(at.Left) + (Math.Min(index, at.Run.Count) * GetVisibleSize(at.Run));
            if (index <= at.Run.Count)
            {
                break;
            }

            index -= at.Run.Count;
            node = at.Right;
        }

        return start;
    }

    /// <summary>Finds the visible line at a distance from the start of the first one.</summary>
    /// <param name="position">The distance. Before the start it gives the first visible line, and after the end the last one.</param>
    /// <returns>The line, or -1 when none is visible.</returns>
    /// <exception cref="ArgumentException"><paramref name="position"/> is not a number.</exception>
    public int Find(double position)
    {
        Watch();
        if (double.IsNaN(position))
        {
            throw new ArgumentException("It is not a number.", nameof(position));
        }

        if (_root == None || _nodes[_root].AllVisible == 0)
        {
            return -1;
        }

        var (first, node) = (0, _root);
        while (true)
        {
            ref readonly var at = ref _nodes[node];
            var size = GetVisibleSize(at.Run);
            var (length, all, visible) = at.Left == None ? default : (GetLength(at.Left), _nodes[at.Left].All, _nodes[at.Left].AllVisible);
            var isLastVisible = size == 0 && (at.Right == None || _nodes[at.Right].AllVisible == 0);
            if (visible > 0 && (position < length || isLastVisible))
            {
                node = at.Left;
                continue;
            }

            position -= length;
            first += all;
            var own = at.Run.Count * size;
            if (size > 0 && (position < own || at.Right == None || _nodes[at.Right].AllVisible == 0))
            {
                // A division can end just below the number of a line that begins exactly there.
                var line = (int)Math.Clamp(position / size, 0, at.Run.Count - 1);
                return first + (line + 1 < at.Run.Count && (line + 1) * size <= position ? line + 1 : line);
            }

            position -= own;
            first += at.Run.Count;
            node = at.Right;
        }
    }

    /// <summary>Gets how many of some lines are visible, for example to count on in a series that leaves out hidden rows.</summary>
    /// <param name="first">The first one.</param>
    /// <param name="count">How many.</param>
    /// <returns>How many of them are neither hidden nor in a closed group.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Not all of these lines exist.</exception>
    public int CountVisible(int first, int count)
    {
        Verify(first, count);
        return CountVisibleBefore(first + count) - CountVisibleBefore(first);
    }

    /// <summary>Gets how many lines before one are visible.</summary>
    /// <param name="index">The line, or <see cref="Count"/>.</param>
    internal int CountVisibleBefore(int index)
    {
        Watch();
        var (count, node) = (0, _root);
        while (node != None)
        {
            ref readonly var at = ref _nodes[node];
            var (before, visible) = at.Left == None ? default : (_nodes[at.Left].All, _nodes[at.Left].AllVisible);
            if (index < before)
            {
                node = at.Left;
                continue;
            }

            index -= before;
            count += visible + (at.Run.IsVisible ? Math.Min(index, at.Run.Count) : 0);
            index -= at.Run.Count;
            node = index <= 0 ? None : at.Right;
        }

        return count;
    }

    /// <summary>Gets a visible line by its number among the visible ones.</summary>
    /// <param name="number">The number, from 0 on.</param>
    /// <returns>The line, or -1 when there are not so many.</returns>
    internal int GetVisible(int number)
    {
        Watch();
        if (number < 0 || _root == None || number >= _nodes[_root].AllVisible)
        {
            return -1;
        }

        var (first, node) = (0, _root);
        while (true)
        {
            ref readonly var at = ref _nodes[node];
            var (all, visible) = at.Left == None ? default : (_nodes[at.Left].All, _nodes[at.Left].AllVisible);
            if (number < visible)
            {
                node = at.Left;
                continue;
            }

            number -= visible;
            first += all;
            if (at.Run.IsVisible)
            {
                if (number < at.Run.Count)
                {
                    return first + number;
                }

                number -= at.Run.Count;
            }

            first += at.Run.Count;
            node = at.Right;
        }
    }

    /// <summary>Adds lines with the default size. Between two lines of a group they belong to it, and are hidden when it is closed.</summary>
    /// <param name="index">Where the first one of them is then.</param>
    /// <param name="count">How many.</param>
    /// <exception cref="ArgumentOutOfRangeException">There is no such place, or there would be too many lines.</exception>
    /// <exception cref="InvalidOperationException">A grid on another thread shows it.</exception>
    public void Insert(int index, int count) => Insert(index, count, [GetBetween(index) with { Count = count }]);

    /// <summary>Brings lines back that <see cref="Remove"/> has taken out, with their sizes. This is for undo.</summary>
    /// <param name="index">Where the first one of them is then.</param>
    /// <param name="part">The lines.</param>
    /// <exception cref="ArgumentNullException"><paramref name="part"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">There is no such place, or there would be too many lines.</exception>
    /// <exception cref="InvalidOperationException">A grid on another thread shows it.</exception>
    public void Insert(int index, CellAxisPart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        Insert(index, part.Count, part.Runs);
    }

    /// <summary>Takes lines out.</summary>
    /// <param name="first">The first line.</param>
    /// <param name="count">How many.</param>
    /// <returns>What <see cref="Insert(int, CellAxisPart)"/> needs to bring them back, also their places in groups.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Not all of these lines exist.</exception>
    /// <exception cref="InvalidOperationException">A grid on another thread shows it.</exception>
    public CellAxisPart Remove(int first, int count)
    {
        Verify(first, count);
        if (count == 0)
        {
            return new CellAxisPart([], 0);
        }

        var (before, rest) = Split(_root, first);
        var (taken, after) = Split(rest, count);
        var runs = new List<CellAxisRun>();
        Visit(taken, (in run) => runs.Add(run));
        Free(taken);
        _root = Join(before, after);
        Changed(new CellAxisChange(CellAxisChangeKind.Remove, first, count));
        return new CellAxisPart([.. runs], count);
    }

    /// <summary>Brings lines to another place. Each one keeps its size and the level of its group.</summary>
    /// <param name="first">The first line.</param>
    /// <param name="count">How many.</param>
    /// <param name="newIndex">Where the first one of them is after that.</param>
    /// <exception cref="ArgumentOutOfRangeException">Not all of these lines exist, or there is no such place.</exception>
    /// <exception cref="InvalidOperationException">A grid on another thread shows it.</exception>
    public void Move(int first, int count, int newIndex)
    {
        Verify(first, count);
        ArgumentOutOfRangeException.ThrowIfNegative(newIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(newIndex, PeekCount - count);
        if (count == 0 || newIndex == first)
        {
            return;
        }

        var (before, rest) = Split(_root, first);
        var (taken, after) = Split(rest, count);
        (before, after) = Split(Join(before, after), newIndex);
        _root = Join(Join(before, taken), after);
        Changed(new CellAxisChange(CellAxisChangeKind.Move, first, count, newIndex));
    }

    /// <summary>Gets what has changed since a position. The caller runs again with the next change.</summary>
    /// <param name="position">The position of the last call, or -1 at first.</param>
    /// <param name="changes">The changes, which are valid until the next one.</param>
    /// <returns>Whether all changes since then are known. Otherwise the caller looks at everything again.</returns>
    internal bool TryGetChanges(ref long position, out ReadOnlySpan<CellAxisChange> changes)
    {
        var (last, old) = (_version.Value, position);
        position = last;
        var count = last - old;
        if (old < 0 || count > _changes.Count)
        {
            changes = default;
            return false;
        }

        changes = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_changes)[(_changes.Count - (int)count)..];
        return true;
    }

    /// <summary>Lets something take over the changes before they are forgotten. It is not kept alive.</summary>
    internal void AddFollower(ICellAxisFollower follower)
    {
        for (var i = _followers.Count - 1; i >= 0; i--)
        {
            if (!_followers[i].TryGetTarget(out var known) || ReferenceEquals(known, follower))
            {
                _followers.RemoveAt(i);
            }
        }

        _followers.Add(new WeakReference<ICellAxisFollower>(follower));
    }

    private static void ThrowIfNoSize(double size, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(size))] string? name = null)
    {
        if (!(size > 0) || double.IsInfinity(size))
        {
            throw new ArgumentOutOfRangeException(name, size, "A size is a positive, finite number.");
        }
    }

    private double GetVisibleSize(in CellAxisRun run) => !run.IsVisible ? 0 : run.Size == 0 ? _defaultSize : run.Size;

    private double GetLength(int node)
    {
        if (node == None)
        {
            return 0;
        }

        ref readonly var at = ref _nodes[node];
        return at.AllOwn + (at.AllDefault * _defaultSize);
    }

    private void Watch() => _ = _version.Value;

    /// <summary>Lets everything that follows the lines take over what is new: the merged cells, and the selection of each grid.</summary>
    internal void TellFollowers()
    {
        using var untracked = Run.Untracked();
        foreach (var follower in _followers)
        {
            if (follower.TryGetTarget(out var known))
            {
                known.Follow();
            }
        }
    }

    private void Changed(CellAxisChange change)
    {
        _changes.Add(change);
        _version.Value = _version.Peek() + 1;
        var isFull = _changes.Count > KeptChanges * 2;
        if (isFull || change.Kind != CellAxisChangeKind.Size)
        {
            // At once: what follows both the rows and the columns needs their changes in the order in which they came.
            TellFollowers();
        }

        if (isFull)
        {
            _changes.RemoveRange(0, KeptChanges);
        }
    }

    private void Verify(int first, int count)
    {
        _version.VerifyAccess();
        ArgumentOutOfRangeException.ThrowIfNegative(first);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, PeekCount - first);
    }

    private void Insert(int index, int count, ReadOnlySpan<CellAxisRun> runs)
    {
        _version.VerifyAccess();
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, PeekCount);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, int.MaxValue - 1 - PeekCount);
        if (count == 0)
        {
            return;
        }

        var (before, after) = Split(_root, index);
        foreach (ref readonly var run in runs)
        {
            before = Join(before, Create(run));
        }

        _root = Join(before, after);
        Changed(new CellAxisChange(CellAxisChangeKind.Insert, index, count));
    }

    /// <summary>Changes all runs of some lines.</summary>
    private void Update(int first, int count, Func<CellAxisRun, CellAxisRun> change)
    {
        Verify(first, count);
        if (count == 0)
        {
            return;
        }

        var (before, rest) = Split(_root, first);
        var (taken, after) = Split(rest, count);
        var hasChanged = false;
        var runs = new List<CellAxisRun>();
        Visit(taken, (in run) =>
        {
            var next = change(run);
            hasChanged |= !next.IsLike(run);
            if (runs.Count > 0 && runs[^1].IsLike(next))
            {
                runs[^1] = next with { Count = runs[^1].Count + next.Count };
            }
            else
            {
                runs.Add(next);
            }
        });
        if (hasChanged)
        {
            Free(taken);
            taken = None;
            foreach (var run in runs)
            {
                taken = Join(taken, Create(run));
            }
        }

        _root = Join(Join(before, taken), after);
        if (hasChanged)
        {
            Changed(new CellAxisChange(CellAxisChangeKind.Size, first, count));
        }
    }

    private int Create(in CellAxisRun run)
    {
        // Xorshift: cheap, and the same in each run of a test.
        _random ^= _random << 13;
        _random ^= _random >> 17;
        _random ^= _random << 5;
        var node = new Node { Run = run, Left = None, Right = None, Order = _random };
        int index;
        if (_free != None)
        {
            index = _free;
            _free = _nodes[index].Left;
            _nodes[index] = node;
        }
        else
        {
            index = _count++;
            if (index == _nodes.Length)
            {
                Array.Resize(ref _nodes, index * 2);
            }

            _nodes[index] = node;
        }

        Sum(index);
        return index;
    }

    private void Free(int node)
    {
        if (node != None)
        {
            Free(_nodes[node].Left);
            Free(_nodes[node].Right);
            _nodes[node] = new Node { Left = _free, Right = None };
            _free = node;
        }
    }

    /// <summary>Counts again what is below a node.</summary>
    private void Sum(int node)
    {
        ref var at = ref _nodes[node];
        var (run, isVisible) = (at.Run, at.Run.IsVisible);
        (at.All, at.AllVisible, at.AllDefault, at.AllOwn)
            = (run.Count, isVisible ? run.Count : 0, isVisible && run.Size == 0 ? run.Count : 0, isVisible ? run.Count * run.Size : 0);
        (at.Lowest, at.Highest, at.ClosedForAll) = (run.Level, run.Level, run.Closed);
        Add(ref at, at.Left);
        Add(ref at, at.Right);

        void Add(ref Node at, int child)
        {
            if (child != None)
            {
                ref readonly var other = ref _nodes[child];
                at.All += other.All;
                at.AllVisible += other.AllVisible;
                at.AllDefault += other.AllDefault;
                at.AllOwn += other.AllOwn;
                (at.Lowest, at.Highest) = (Math.Min(at.Lowest, other.Lowest), Math.Max(at.Highest, other.Highest));
                at.ClosedForAll &= other.ClosedForAll;
            }
        }
    }

    /// <summary>Cuts a tree before a line.</summary>
    private (int Before, int After) Split(int node, int count)
    {
        if (node == None)
        {
            return (None, None);
        }

        var at = _nodes[node];
        var before = at.Left == None ? 0 : _nodes[at.Left].All;
        if (count <= before)
        {
            var (first, second) = Split(at.Left, count);
            _nodes[node].Left = second;
            Sum(node);
            return (first, node);
        }

        if (count >= before + at.Run.Count)
        {
            var (first, second) = Split(at.Right, count - before - at.Run.Count);
            _nodes[node].Right = first;
            Sum(node);
            return (node, second);
        }

        // The cut is in the run.
        var rest = Merge(Create(at.Run with { Count = at.Run.Count - (count - before) }), at.Right);
        _nodes[node].Run = at.Run with { Count = count - before };
        _nodes[node].Right = None;
        Sum(node);
        return (node, rest);
    }

    /// <summary>Puts a tree behind another one. Two runs that are the same become one.</summary>
    private int Join(int first, int second)
    {
        if (first == None || second == None)
        {
            return first == None ? second : first;
        }

        var (last, next) = (first, second);
        while (_nodes[last].Right != None)
        {
            last = _nodes[last].Right;
        }

        while (_nodes[next].Left != None)
        {
            next = _nodes[next].Left;
        }

        var run = _nodes[next].Run;
        if (_nodes[last].Run.IsLike(run))
        {
            (next, second) = Split(second, run.Count);
            Free(next);
            Grow(first, run.Count);
        }

        return Merge(first, second);
    }

    /// <summary>Makes the last run of a tree longer.</summary>
    private void Grow(int node, int count)
    {
        if (_nodes[node].Right is not None and var right)
        {
            Grow(right, count);
        }
        else
        {
            _nodes[node].Run = _nodes[node].Run with { Count = _nodes[node].Run.Count + count };
        }

        Sum(node);
    }

    private int Merge(int first, int second)
    {
        if (first == None || second == None)
        {
            return first == None ? second : first;
        }

        if (_nodes[first].Order >= _nodes[second].Order)
        {
            var right = Merge(_nodes[first].Right, second);
            _nodes[first].Right = right;
            Sum(first);
            return first;
        }

        var left = Merge(first, _nodes[second].Left);
        _nodes[second].Left = left;
        Sum(second);
        return second;
    }

    /// <summary>Gets the groups that are closed for each one of some lines, a bit for each level.</summary>
    internal int GetClosedForAll(int first, int count)
    {
        Watch();
        return Find(_root, first, first + count);

        int Find(int node, int from, int to)
        {
            if (node == None || from >= to)
            {
                return 0xFF;
            }

            ref readonly var at = ref _nodes[node];
            if (from <= 0 && to >= at.All)
            {
                return at.ClosedForAll;
            }

            var before = at.Left == None ? 0 : _nodes[at.Left].All;
            var end = before + at.Run.Count;
            return (from < before ? Find(at.Left, from, to) : 0xFF) & (from < end && to > before ? at.Run.Closed : 0xFF) & (to > end ? Find(at.Right, from - end, to - end) : 0xFF);
        }
    }

    private int FindNode(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, PeekCount);
        var node = _root;
        while (true)
        {
            ref readonly var at = ref _nodes[node];
            var before = at.Left == None ? 0 : _nodes[at.Left].All;
            if (index < before)
            {
                node = at.Left;
                continue;
            }

            index -= before;
            if (index < at.Run.Count)
            {
                return node;
            }

            index -= at.Run.Count;
            node = at.Right;
        }
    }

    private void Visit(int node, RunVisitor visitor)
    {
        if (node != None)
        {
            Visit(_nodes[node].Left, visitor);
            visitor(_nodes[node].Run);
            Visit(_nodes[node].Right, visitor);
        }
    }

    private delegate void RunVisitor(in CellAxisRun run);

    private struct Node
    {
        public CellAxisRun Run;
        public double AllOwn;
        public int Left;
        public int Right;
        public uint Order;
        public int All;
        public int AllVisible;
        public int AllDefault;
        public byte Lowest;
        public byte Highest;

        // The groups that are closed for each line.
        public byte ClosedForAll;
    }
}
