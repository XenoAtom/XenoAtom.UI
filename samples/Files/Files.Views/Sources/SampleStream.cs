// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;

namespace Files.Sources;

/// <summary>Fills a part of a content that is not in memory. It gives the same bytes each time.</summary>
/// <param name="position">Where the part begins.</param>
/// <param name="part">The part. It has zeros.</param>
internal delegate void SampleContent(long position, Span<byte> part);

/// <summary>What stays with a sample file when it is copied or renamed.</summary>
internal sealed record SampleFile(SampleContent Read, string? Description);

/// <summary>Reads a file of the played disk that is too large for the memory, such as a film. Its bytes are made while somebody reads them.</summary>
/// <param name="length">The number of bytes.</param>
/// <param name="file">Makes them, or <see langword="null"/> for zeros.</param>
internal sealed class SampleStream(long length, SampleFile? file) : Stream, IDescribedImage
{
    public string? Description => file?.Description;

    public override bool CanRead => true;

    public override bool CanSeek => true;

    public override bool CanWrite => false;

    public override long Length => length;

    public override long Position { get; set; }

    public override int Read(Span<byte> buffer)
    {
        buffer = buffer[..(int)Math.Clamp(length - Position, 0, buffer.Length)];
        buffer.Clear();
        file?.Read(Position, buffer);
        Position += buffer.Length;
        return buffer.Length;
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override long Seek(long offset, SeekOrigin origin) => Position = Math.Max(0, offset + origin switch
    {
        SeekOrigin.Current => Position,
        SeekOrigin.End => length,
        _ => 0,
    });

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
