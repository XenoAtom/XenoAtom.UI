// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws progress as a row of blocks, or of dots when the blocks are as round as they are high.</summary>
public class BlockProgressLook : ProgressBarLook
{
    // So many blocks at the end can still fade in.
    private const int Fading = 3;

    // The number of the part of the first block.
    private const int FirstBlock = 100;

    /// <summary>Initializes a new instance of the <see cref="BlockProgressLook"/> class.</summary>
    public BlockProgressLook() => (Height, Radius) = (12, 0);

    /// <summary>Gets the width of a block. By default 10. The spaces become a little wider or narrower, so that the last block ends with the bar.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1, or not finite.</exception>
    public double BlockWidth
    {
        get;
        init => field = value >= 1 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The width is at least 1.");
    } = 10;

    /// <summary>Gets the radius of the corners of a block. By default 2.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 0.</exception>
    public double BlockRadius
    {
        get;
        init => field = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The radius is at least 0.");
    } = 2;

    /// <summary>Gets the space between two blocks. By default 3.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1, or not finite.</exception>
    public double Space
    {
        get;
        init => field = value >= 1 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The space is at least 1.");
    } = 3;

    /// <inheritdoc/>
    protected override void DrawRest(ProgressBar control, DrawContext context, RectF64 track) => DrawBlocks(control, context, track, RestColor, 0, int.MaxValue);

    /// <inheritdoc/>
    protected override void DrawFill(ProgressBar control, DrawContext context, RectF64 track, ThemeColor color) => DrawBlocks(control, context, track, color, 0, int.MaxValue);

    /// <inheritdoc/>
    private protected override void DrawBar(ProgressBar control, DrawContext context, RectF64 track)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (color, count) = (GetColor(control), GetBlocks(track).Count);
        var (_, end) = control.GetMoments();

        // The blocks stay at their places, so this part is empty. It tells whether the bar was seen before.
        ProgressShape.Wait(control, context, ProgressShape.Piece, track.Width);
        if (control.Done is null && IsAtWork(control) && !control.SystemWindow!.Application!.TracksReducedMotion)
        {
            DrawRest(control, context, track);
            var run = Keep(control, static () => new Runner());
            context.Loop(run.Get(this, track, count), track, color, ProgressShape.GetSpeed(control), start: default, rest: double.NaN);
            return;
        }

        // Without a value the ones in the middle wait.
        var (first, lit) = ProgressShape.GetDone(control, ProgressShape.GetSignRoom(control, track.Height), ProgressShape.IsCut(control, track.Height)) is { } done ? (0, GetLit(done, count)) : (count / 3, count - (count / 3));

        // The sign takes the place of the last one.
        var hasSign = lit > first && (control.IsPaused || control.IsFailed) && track.Height >= ProgressShape.LeastSign;
        var last = hasSign ? lit - 1 : lit;
        DrawBlocks(control, context, track, RestColor, 0, last);
        DrawBlocks(control, context, track, RestColor, lit, int.MaxValue);
        if (control.SecondDone is { } second)
        {
            DrawBlocks(control, context, track, context.GetColor(color).WithAlpha(ProgressShape.SecondStrength), lit, GetLit(second, count));
        }

        if (hasSign)
        {
            var place = GetBlock(control, track, last);
            var size = Math.Min(Math.Min(place.Width, place.Height), 10);
            ProgressShape.DrawSign(control.IsFailed, context, RectF64.FromSize(place.Center.X - (size / 2), place.Center.Y - (size / 2), size, size), color);
        }

        // The last ones are parts of their own, so that a whole one fades in.
        var still = Math.Max(first, last - Fading);
        DrawBlocks(control, context, track, color, first, still);
        for (var i = still; i < last; i++)
        {
            using (context.FadingIn(FirstBlock + i, ProgressShape.GetLongest(0)))
            {
                DrawBlocks(control, context, track, color, i, i + 1);
            }
        }

        if (end is { } ended)
        {
            DrawGlint(control, context, track, ended, color);
        }
    }

    // The first one is there as soon as something is done, and the last one only when all is.
    private static int GetLit(double done, int count) => done switch
    {
        0 => 0,
        1 => count,
        _ => (int)Math.Clamp(Math.Floor(done * count), 1, Math.Max(1, count - 1)),
    };

    private (double Width, double Pitch, int Count) GetBlocks(RectF64 track) => BlockRow.Get(track.Width, BlockWidth, Space);

    private RectF64 GetBlock(ProgressBar control, RectF64 track, int index)
    {
        var (width, pitch, count) = GetBlocks(track);
        return RectF64.FromSize(track.Left + ((control.IsRightToLeft ? count - 1 - index : index) * pitch), track.Top, width, track.Height);
    }

    private void DrawBlocks(ProgressBar control, DrawContext context, RectF64 track, ThemeColor color, int from, int to)
    {
        var (width, _, count) = GetBlocks(track);
        for (var i = from; i < Math.Min(to, count); i++)
        {
            context.Fill(GetBlock(control, track, i), Math.Min(BlockRadius, Math.Min(width, track.Height) / 2), color);
        }
    }

    /// <summary>The light that runs over the blocks while nobody knows how much is done.</summary>
    private sealed class Runner
    {
        private LoopPicture? _picture;
        private SizeF64 _size;

        public LoopPicture Get(BlockProgressLook look, RectF64 track, int count)
        {
            // A picture is compared by reference, so it stays the same one until the bar has another size.
            if (_picture is null || _size != track.Size)
            {
                var (width, pitch, _) = look.GetBlocks(track);

                // It comes in quickly and goes away slowly. In the last third of the time the bar is empty at its start again.
                var block = LoopMark.Bar(width, track.Height, Math.Min(look.BlockRadius, Math.Min(width, track.Height) / 2))
                    .Opacity(LoopValue.Through((0, 0), (.06, 1), (.2, 1), (.42, 0), (1, 0)));
                (_size, _picture) = (track.Size, new LoopPicture(1.2 * ProgressShape.Way.Duration, block.Row(count, pitch, .75 / count)) { Width = track.Width, Height = track.Height, IsDirectional = true });
            }

            return _picture;
        }
    }
}
