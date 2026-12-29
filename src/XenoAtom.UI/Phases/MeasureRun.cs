// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Phases;

/// <summary>
/// Asks a visual for its size. Its parent starts it with new constraints. When something changes that the visual has read, the queue runs it
/// with the same constraints again, and the parent hears of it only when the size is another one.
/// </summary>
internal sealed class MeasureRun(Visual visual) : Run
{
    private LayoutConstraints _constraints;
    private TextKind _text;
    private bool _hasResult;

    // Its parent waits for the answer, so it needs no message.
    private bool _isAsked;

    // The parent has used an answer for other constraints too. What that one has read is not known any more.
    private bool _hasOtherAnswers;

    public SizeHints Result { get; private set; }

    /// <summary>Gets the kind of text that the visual around gives.</summary>
    public TextKind Text => _text;

    public override int Order => Phase.Measure.GetOrder(visual.Depth);

    public override string ToString() => $"Measure {visual}";

    public SizeHints Ask(in LayoutConstraints constraints, TextKind text)
    {
        _isAsked = true;
        try
        {
            if (!_hasResult || constraints != _constraints || text != _text)
            {
                _hasOtherAnswers |= _hasResult;
                _constraints = constraints;
                _text = text;
                Invalidate();
            }

            Update();
        }
        finally
        {
            _isAsked = false;
        }

        return Result;
    }

    protected override void Execute()
    {
        visual.Window?.Frames?.Measured(isAsked: _isAsked);
        var result = visual.MeasureWithMargin(new MeasureContext(visual, _constraints, _text));
        var isChanged = !_hasResult || result != Result || _hasOtherAnswers;
        Result = result;
        _hasResult = true;
        visual.InvalidateArrange();
        if (isChanged && !_isAsked)
        {
            _hasOtherAnswers = false;
            visual.Parent?.InvalidateMeasure();
        }
    }

    protected override void OnInvalidated(in RunInvalidation invalidation)
    {
        if (!_isAsked)
        {
            visual.Window?.Queue.Enqueue(this, invalidation);
        }
    }
}
