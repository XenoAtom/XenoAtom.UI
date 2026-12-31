// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Phases;

/// <summary>
/// One answer of a visual to the question for its size: the constraints, the size, and all that was read for it. When something of this changes, the
/// queue runs it with the same constraints again, and those who have used the answer hear of it only when the size is another one.
/// </summary>
/// <remarks>
/// A visual has as many of them as its parent has questions, and each one is a run of its own. With a single one, a value that was read only for the
/// first question would be forgotten with the second one.
/// </remarks>
internal sealed class MeasureRun(Visual visual, int index) : Run, IVisualRun
{
    /// <summary>The bit in <see cref="Askers"/> for the arrange run of the parent. The bits below are for its answers.</summary>
    public const int ArrangeAsker = 31;

    /// <summary>The bit for a window, which nobody asks.</summary>
    public const int NoAsker = 30;

    // Its parent waits for the answer, so it needs no message.
    private int _waiting = -1;

    /// <summary>Gets the place among the answers of the visual. It is the bit in the <see cref="Askers"/> of the visuals in it.</summary>
    public int Index => index;

    /// <summary>Gets or sets another answer of the visual, see <see cref="MeasureRuns"/>.</summary>
    public MeasureRun? Next { get; set; }

    /// <summary>Gets or sets who has used this answer, one bit for each.</summary>
    public uint Askers { get; set; }

    public LayoutConstraints Constraints { get; private set; }

    /// <summary>Gets the kind of text that the visual around gives.</summary>
    public TextKind Text { get; private set; }

    public bool HasResult { get; private set; }

    public SizeHints Result { get; private set; }

    public Visual Visual => visual;

    public override int Order => Phase.Measure.GetOrder(visual.Depth);

    public override string ToString() => $"Measure {visual}";

    /// <summary>Makes this the answer to another question.</summary>
    public void Reset(in LayoutConstraints constraints, TextKind text)
    {
        (Constraints, Text, HasResult) = (constraints, text, false);
        Invalidate();
    }

    /// <summary>Makes sure that nobody uses this answer again, because what it depends on was not a value that it has read.</summary>
    public void Forget() => HasResult = false;

    /// <summary>
    /// Gets whether this answer is right for less room too. It is when the visual does not need what is missing, see <see cref="Visual.OnMeasure"/>.
    /// </summary>
    public bool IsRightFor(in LayoutConstraints constraints, TextKind text)
        => HasResult && !IsInvalid && text == Text && !Visual.IsMeasuredForRoom
            && Constraints.MaxWidth >= constraints.MaxWidth && Result.Natural.Width <= constraints.MaxWidth
            && Constraints.MaxHeight >= constraints.MaxHeight && Result.Natural.Height <= constraints.MaxHeight;

    /// <summary>Gets the answer of now.</summary>
    /// <param name="asker">Who needs it.</param>
    public SizeHints Get(int asker)
    {
        Askers |= 1u << asker;
        _waiting = asker;
        try
        {
            Update();
        }
        finally
        {
            _waiting = -1;
        }

        if (IsInvalid)
        {
            // It has corrected a value that it had read. The queue runs it again, and then the one who asked hears of it like all others.
            visual.SystemWindow?.Queue.Enqueue(this);
        }

        return Result;
    }

    protected override void Execute()
    {
        visual.SystemWindow?.Frames?.Measured(isAsked: _waiting >= 0);
        visual.ForgetAnswersFor(index);
        SizeHints result;
        try
        {
            result = visual.MeasureWithMargin(new MeasureContext(visual, Constraints, Text, index));
        }
        catch (Exception exception) when (FailedParts.TryShow(visual, exception))
        {
            // Another content comes before the end of the frame.
            result = default;
        }

        visual.SystemWindow?.Application?.Changes?.Measured(this, visual, HasResult ? Result.Natural : null, result.Natural);
        var isChanged = !HasResult || result != Result;
        (Result, HasResult) = (result, true);
        visual.InvalidateArrange();
        if (isChanged)
        {
            visual.PlaceParent?.InvalidateAnswers(_waiting < 0 ? Askers : Askers & ~(1u << _waiting));
        }
    }

    protected override void OnInvalidated(in RunInvalidation invalidation)
    {
        // An answer that nobody uses runs again when somebody asks for it.
        if (_waiting < 0 && Askers != 0)
        {
            visual.SystemWindow?.Queue.Enqueue(this, invalidation);
        }
    }
}
