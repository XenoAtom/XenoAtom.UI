// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A line of a <see cref="LogDocument"/>. It is only the number of the line, and asks the document for the rest.</summary>
/// <remarks>Read it on the UI thread, as the document. The oldest lines leave the document when it is full, and then they are empty.</remarks>
public readonly struct LogLine : IEquatable<LogLine>
{
    private readonly LogDocument? _document;

    internal LogLine(LogDocument document, long number) => (_document, Number) = (document, number);

    /// <summary>Gets the number of the line. No other line of the document ever has the same.</summary>
    public long Number { get; }

    /// <summary>Gets how much it matters.</summary>
    public LogSeverity Severity => TryFind(out var block, out var index) ? block!.GetSeverity(index) : LogSeverity.Info;

    /// <summary>Gets when it was written.</summary>
    public DateTimeOffset Time => TryFind(out var block, out var index) ? block!.GetTime(index) : default;

    /// <summary>Gets the part of the program from which it comes, or nothing.</summary>
    public ReadOnlySpan<char> Source => TryFind(out var block, out var index) ? block!.GetSource(index) : default;

    /// <summary>Gets the text, without any escape sequence. Do not keep it: the memory gets another line later.</summary>
    public ReadOnlySpan<char> Text => TryFind(out var block, out var index) ? block!.GetText(index) : default;

    /// <summary>
    /// Gets how many lines are missing at this place, because they have come faster than the application could take them. It is 0 for each line that somebody has written. The place of
    /// lines that are missing has no text.
    /// </summary>
    public long DroppedCount => TryFind(out var block, out var index) && block!.IsGap(index) ? block.Dropped : 0;

    internal ReadOnlySpan<LogRun> Runs => TryFind(out var block, out var index) ? block!.GetRuns(index) : default;

    /// <inheritdoc/>
    public bool Equals(LogLine other) => Number == other.Number && ReferenceEquals(_document, other._document);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is LogLine other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Number.GetHashCode();

    /// <summary>Gets the text.</summary>
    /// <returns>The text.</returns>
    public override string ToString() => Text.ToString();

    /// <summary>Compares two lines.</summary>
    /// <param name="left">The first one.</param>
    /// <param name="right">The second one.</param>
    /// <returns>Whether both are the same line of the same document.</returns>
    public static bool operator ==(LogLine left, LogLine right) => left.Equals(right);

    /// <summary>Compares two lines.</summary>
    /// <param name="left">The first one.</param>
    /// <param name="right">The second one.</param>
    /// <returns>Whether they are different.</returns>
    public static bool operator !=(LogLine left, LogLine right) => !left.Equals(right);

    private bool TryFind(out LogBlock? block, out int index)
    {
        if (_document is null)
        {
            (block, index) = (null, 0);
            return false;
        }

        return _document.TryFind(Number, out block, out index);
    }
}
