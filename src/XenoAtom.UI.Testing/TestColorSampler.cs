// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Testing;

/// <summary>The pipette of the system for a <see cref="TestApplication"/>. Nothing appears, and the test is the person who takes a color.</summary>
public sealed class TestColorSampler : IPlatformColorSampler
{
    private readonly TestApplication _app;
    private readonly Lock _lock = new();
    private TaskCompletionSource<Color?>? _answer;

    internal TestColorSampler(TestApplication app) => _app = app;

    /// <summary>Gets or sets whether the system has one. By default it has. A control asks when it comes into the window.</summary>
    public bool IsThere { get; set; } = true;

    /// <summary>Gets or sets the answer to whether the system has one, when it comes late. By default <see langword="null"/>: <see cref="IsThere"/> is the answer.</summary>
    public TaskCompletionSource<bool>? Availability { get; set; }

    /// <summary>Gets whether the pipette is on the screen.</summary>
    public bool IsOpen
    {
        get
        {
            lock (_lock)
            {
                return _answer is not null;
            }
        }
    }

    /// <summary>Takes a color of the screen.</summary>
    /// <param name="color">The color.</param>
    /// <exception cref="InvalidOperationException">The pipette is not on the screen.</exception>
    public void Answer(Color color)
    {
        _app.Record($"take {color} from the screen");
        End().TrySetResult(color);
        _app.Turn();
    }

    /// <summary>Puts the pipette away without a color, as Escape does.</summary>
    /// <exception cref="InvalidOperationException">The pipette is not on the screen.</exception>
    public void Cancel()
    {
        _app.Record("put the pipette away");
        End().TrySetResult(null);
        _app.Turn();
    }

    /// <summary>Lets the pipette end as when the system cannot show it.</summary>
    /// <param name="reason">Why it cannot.</param>
    /// <exception cref="InvalidOperationException">The pipette is not on the screen.</exception>
    public void Fail(string reason)
    {
        _app.Record("the system cannot show the pipette");
        End().TrySetException(new IOException(reason));
        _app.Turn();
    }

    ValueTask<bool> IPlatformColorSampler.CanPickAsync(CancellationToken cancellationToken) => Availability is { } answer ? new(answer.Task.WaitAsync(cancellationToken)) : new(IsThere);

    ValueTask<Color?> IPlatformColorSampler.PickAsync(CancellationToken cancellationToken)
    {
        var answer = new TaskCompletionSource<Color?>();
        lock (_lock)
        {
            // Only one is on the screen.
            _answer?.TrySetResult(null);
            _answer = answer;
        }

        cancellationToken.Register(() =>
        {
            lock (_lock)
            {
                _answer = ReferenceEquals(_answer, answer) ? null : _answer;
            }

            answer.TrySetCanceled(cancellationToken);
        });
        return new ValueTask<Color?>(answer.Task);
    }

    private TaskCompletionSource<Color?> End()
    {
        lock (_lock)
        {
            var answer = _answer ?? throw new InvalidOperationException("The pipette is not on the screen.");
            _answer = null;
            return answer;
        }
    }
}
