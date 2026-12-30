// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.InteropServices;

namespace XenoAtom.UI.Controls;

/// <summary>Memory for some lines of a log, which is used again for others. What is written once stays until then, so one thread can read it while another one adds lines behind.</summary>
/// <remarks>The texts with their styles go up from the start, and what is known of each line goes down from the end. So it is full only when nothing fits any more.</remarks>
internal sealed class LogBlock
{
    /// <summary>The number of characters. It is not so large that the garbage collector never moves it.</summary>
    public const int Size = 32 * 1024;

    /// <summary>The number of bytes.</summary>
    public const int Bytes = Size * sizeof(char);

    private static readonly int s_lineSize = Marshal.SizeOf<Line>() / sizeof(char);
    private static readonly int s_runSize = Marshal.SizeOf<LogRun>() / sizeof(char);

    private readonly char[] _memory = GC.AllocateUninitializedArray<char>(Size);
    private int _used;
    private int _count;

    /// <summary>Gets or sets the number of the first line. The reader gives it, because lines can be dropped before.</summary>
    public long First { get; set; }

    /// <summary>Gets or sets how many lines were dropped before this block. When there are some, its first line says so.</summary>
    public long Dropped { get; set; }

    /// <summary>Gets the number of lines that were written.</summary>
    public int WrittenCount => _count;

    /// <summary>Gets the number of lines, with the one that says that others were dropped.</summary>
    public int Count => _count + (Dropped > 0 ? 1 : 0);

    public void Clear() => (_used, _count, First, Dropped) = (0, 0, 0, 0);

    /// <summary>Adds a line when there is room for it.</summary>
    public bool TryAdd(LogSeverity severity, DateTimeOffset time, ReadOnlySpan<char> source, ReadOnlySpan<char> text, ReadOnlySpan<LogRun> runs)
    {
        var needed = source.Length + text.Length + (runs.Length * s_runSize);
        if (_used + needed + ((_count + 1) * s_lineSize) > Size)
        {
            return false;
        }

        Debug.Assert(text.Length <= LogTextReader.MaxLength && source.Length <= LogDocument.MaxSourceLength && runs.Length <= LogTextReader.MaxRuns);
        var start = _used;
        source.CopyTo(_memory.AsSpan(start));
        text.CopyTo(_memory.AsSpan(start + source.Length));
        MemoryMarshal.Cast<LogRun, char>(runs).CopyTo(_memory.AsSpan(start + source.Length + text.Length));
        GetLine(_count) = new Line(time.Ticks, start, (short)time.TotalOffsetMinutes, (ushort)source.Length, (ushort)text.Length, (ushort)runs.Length, severity);
        _used += needed;
        _count++;
        return true;
    }

    /// <summary>Gets whether a line is no line, but says that others are missing.</summary>
    public bool IsGap(int index) => index == 0 && Dropped > 0;

    public LogSeverity GetSeverity(int index) => IsGap(index) ? LogSeverity.Warning : Get(index).Severity;

    public DateTimeOffset GetTime(int index)
    {
        // Where lines are missing, it is the time of the next one.
        ref var line = ref IsGap(index) ? ref GetLine(0) : ref Get(index);
        return new DateTimeOffset(line.Ticks, TimeSpan.FromMinutes(line.Offset));
    }

    public ReadOnlySpan<char> GetSource(int index)
    {
        if (IsGap(index))
        {
            return default;
        }

        ref var line = ref Get(index);
        return _memory.AsSpan(line.Start, line.SourceLength);
    }

    public ReadOnlySpan<char> GetText(int index)
    {
        if (IsGap(index))
        {
            return default;
        }

        ref var line = ref Get(index);
        return _memory.AsSpan(line.Start + line.SourceLength, line.TextLength);
    }

    public ReadOnlySpan<LogRun> GetRuns(int index)
    {
        if (IsGap(index))
        {
            return default;
        }

        ref var line = ref Get(index);
        return MemoryMarshal.Cast<char, LogRun>(_memory.AsSpan(line.Start + line.SourceLength + line.TextLength, line.RunCount * s_runSize));
    }

    private ref Line Get(int index) => ref GetLine(Dropped > 0 ? index - 1 : index);

    private ref Line GetLine(int index) => ref MemoryMarshal.AsRef<Line>(MemoryMarshal.AsBytes(_memory.AsSpan(Size - ((index + 1) * s_lineSize), s_lineSize)));

    /// <summary>What is known of a line besides its text. It stands on any character, so none of its members needs a place of its own.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private readonly record struct Line(long Ticks, int Start, short Offset, ushort SourceLength, ushort TextLength, ushort RunCount, LogSeverity Severity);
}
