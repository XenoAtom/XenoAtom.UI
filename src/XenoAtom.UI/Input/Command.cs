// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Input;

/// <summary>Something that an application can do: one object for a button, a menu, a shortcut, and for a tool that asks what the application can do.</summary>
/// <remarks>
/// <code>
/// var save = new Command("Save", SaveAsync)
/// {
///     Gesture = KeyGesture.Primary(Key.S),
///     CanExecute = () => document.IsChanged,
/// };
/// window.Commands.Add(save);
/// var button = new Button(save);
/// </code>
/// </remarks>
public sealed partial class Command
{
    private readonly Action<CommandContext>? _action;
    private readonly Func<CommandContext, Task>? _function;
    private readonly Computed<bool>? _canExecute;
    private readonly Computed<bool>? _isChecked;
    private CancellationTokenSource? _cancellation;

    /// <summary>Initializes a new instance of the <see cref="Command"/> class.</summary>
    /// <param name="text">What a user reads on a button and in a menu.</param>
    /// <param name="execute">What it does.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public Command(string text, Action execute) : this(text)
    {
        ArgumentNullException.ThrowIfNull(execute);
        _action = _ => execute();
    }

    /// <summary>Initializes a new instance of the <see cref="Command"/> class.</summary>
    /// <param name="text">What a user reads on a button and in a menu.</param>
    /// <param name="execute">What it does. It gets to know who has run it.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public Command(string text, Action<CommandContext> execute) : this(text)
    {
        ArgumentNullException.ThrowIfNull(execute);
        _action = execute;
    }

    /// <summary>Initializes a new instance of the <see cref="Command"/> class for something that takes a while. The command is off until it has ended.</summary>
    /// <param name="text">What a user reads on a button and in a menu.</param>
    /// <param name="execute">What it does.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public Command(string text, Func<Task> execute) : this(text)
    {
        ArgumentNullException.ThrowIfNull(execute);
        _function = _ => execute();
    }

    /// <summary>Initializes a new instance of the <see cref="Command"/> class for something that takes a while. The command is off until it has ended.</summary>
    /// <param name="text">What a user reads on a button and in a menu.</param>
    /// <param name="execute">What it does.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public Command(string text, Func<ValueTask> execute) : this(text)
    {
        ArgumentNullException.ThrowIfNull(execute);
        _function = _ => execute().AsTask();
    }

    /// <summary>Initializes a new instance of the <see cref="Command"/> class for something that takes a while. The command is off until it has ended.</summary>
    /// <param name="text">What a user reads on a button and in a menu.</param>
    /// <param name="execute">What it does. It gets to know who has run it, and hears when <see cref="Cancel"/> was called.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public Command(string text, Func<CommandContext, Task> execute) : this(text)
    {
        ArgumentNullException.ThrowIfNull(execute);
        _function = execute;
    }

    /// <summary>Initializes a new instance of the <see cref="Command"/> class for something that takes a while. The command is off until it has ended.</summary>
    /// <param name="text">What a user reads on a button and in a menu.</param>
    /// <param name="execute">What it does. It gets to know who has run it, and hears when <see cref="Cancel"/> was called.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(-1)]
    public Command(string text, Func<CommandContext, ValueTask> execute) : this(text)
    {
        ArgumentNullException.ThrowIfNull(execute);
        _function = context => execute(context).AsTask();
    }

    /// <summary>Gets whether a control has it from the start. Another command with the same keys takes its place.</summary>
    internal bool IsDefault { get; init; }

    private Command(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
    }

    /// <summary>Gets or sets what a user reads on a button and in a menu.</summary>
    [Bindable]
    public partial string Text { get; set; }

    /// <summary>Gets or sets what it does in one sentence, or <see langword="null"/>. A tooltip shows it.</summary>
    [Bindable]
    public partial string? Description { get; set; }

    /// <summary>Gets or sets the icon that a button and a menu show beside the text, such as <see cref="Icons.Save"/>, or <see langword="null"/>.</summary>
    [Bindable]
    public partial IconData? Icon { get; set; }

    /// <summary>Gets the keys, or none. They work where the command is in <see cref="Visual.Commands"/> or <see cref="Application.Commands"/>.</summary>
    public KeySequence Gesture { get; init; }

    /// <summary>Gets whether the command runs again and again while its keys are held down, such as one that moves a line. By default <see langword="false"/>.</summary>
    public bool IsRepeatable { get; init; }

    /// <summary>Gets how much users need it.</summary>
    public CommandImportance Importance { get; init; }

    /// <summary>
    /// Gets a function that tells whether the command can run now, or <see langword="null"/> when it always can. It runs again after a change of a
    /// bindable value that it has read, and once more just before the command runs.
    /// </summary>
    public Func<bool>? CanExecute
    {
        get;
        init => (field, _canExecute) = (value, value is null ? null : new Computed<bool>(value));
    }

    /// <summary>Gets a function that tells whether what the command turns on and off is on, or <see langword="null"/> when it turns nothing on.</summary>
    public Func<bool>? CheckedWhen
    {
        get;
        init => (field, _isChecked) = (value, value is null ? null : new Computed<bool>(value));
    }

    /// <summary>Gets whether it runs now. Only one with a <see cref="Task"/> or a <see cref="ValueTask"/> does for a while.</summary>
    [Bindable]
    public partial bool IsRunning { get; private set; }

    /// <summary>Gets whether it can run now: it does not run yet, and <see cref="CanExecute"/> allows it. A binding can read this.</summary>
    public bool IsEnabled => !IsRunning && _canExecute?.Value != false;

    /// <summary>Gets whether what it turns on and off is on, or <see langword="null"/> when it turns nothing on. A binding can read this.</summary>
    public bool? IsChecked => _isChecked?.Value;

    /// <summary>Runs the command from code. For its <see cref="CommandContext.IsFromProgram"/> it was a program.</summary>
    /// <returns>Whether it has begun. It does not when it is off or runs already.</returns>
    public bool Execute() => Run(null, isFromProgram: true);

    /// <summary>Runs the command from code for a visual. For its <see cref="CommandContext.IsFromProgram"/> it was a program.</summary>
    /// <param name="source">The visual.</param>
    /// <returns>Whether it has begun. It does not when it is off or runs already.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    public bool Execute(Visual source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Run(source, isFromProgram: true);
    }

    /// <summary>Runs the command because of an event, such as the click of a control of your own. It is an act of a person when the event was one.</summary>
    /// <param name="e">The event.</param>
    /// <returns>Whether it has begun. It does not when it is off or runs already.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="e"/> is <see langword="null"/>.</exception>
    public bool Execute(RoutedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return Run(e.Source, e.IsFromProgram);
    }

    /// <summary>Asks a command that runs now to stop, with <see cref="CommandContext.CancellationToken"/>. Else it does nothing.</summary>
    public void Cancel() => _cancellation?.Cancel();

    /// <summary>Gets the text.</summary>
    /// <returns>The text.</returns>
    public override string ToString() => Bind.Text.Peek();

    /// <summary>Called just before it begins, with the visual that has asked. A message that offers it finds out whether it is meant, because the command can show and close others.</summary>
    internal event Action<Visual?>? IsBeginning;

    /// <summary>Called when it has begun. The message that was meant goes then.</summary>
    internal event Action? HasBegun;

    internal bool Run(Visual? source, bool isFromProgram)
    {
        // The code can run because of something else that a person has done.
        using var act = isFromProgram ? ProgramAct.Begin() : default;
        using var context = LoopContext.Enter();

        // The function is asked again: it can have read something that tells nobody of its changes.
        if (Bind.IsRunning.Peek() || CanExecute?.Invoke() == false)
        {
            return false;
        }

        IsBeginning?.Invoke(source);
        if (_action is not null)
        {
            _action(new CommandContext(this, source, isFromProgram, CancellationToken.None));
            HasBegun?.Invoke();
            return true;
        }

        _cancellation = new CancellationTokenSource();
        IsRunning = true;
        _ = RunAsync(new CommandContext(this, source, isFromProgram, _cancellation.Token));
        HasBegun?.Invoke();
        return true;
    }

    private async Task RunAsync(CommandContext context)
    {
        // It comes back to the thread that has begun, which is the UI thread: the state of the command belongs to it.
        ExceptionDispatchInfo? error = null;
        try
        {
            await _function!(context);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            error = ExceptionDispatchInfo.Capture(exception);
        }

        _cancellation!.Dispose();
        _cancellation = null;
        IsRunning = false;
        if (error is null)
        {
            return;
        }

        if (SynchronizationContext.Current is { } loop)
        {
            // It is like an exception of any handler: see Application.Failed.
            loop.Post(static error => ((ExceptionDispatchInfo)error!).Throw(), error);
            return;
        }

        error.Throw();
    }
}
