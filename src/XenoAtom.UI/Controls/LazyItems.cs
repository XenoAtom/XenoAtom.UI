// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What is in an item of a <see cref="TreeView{T, TKey}"/>, read when somebody opens it: the files of a folder, or the answer of a server.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <example>
/// <code>
/// sealed class Folder(string path)
/// {
///     public LazyItems&lt;Folder&gt; Children { get; } = new(token => Task.Run(() => Read(path, token), token));
/// }
/// </code>
/// </example>
/// <remarks>
/// It belongs to the item of the app, so it stays when the item is closed, and two trees can show it. Functions can read its properties, and run again when they change. All of it is used on the UI
/// thread. Only the function that reads decides itself where it runs.
/// </remarks>
public sealed class LazyItems<T>
{
    private readonly Func<CancellationToken, Task<IReadOnlyList<T>>> _load;
    private readonly State<bool> _isLoaded = new(false);
    private readonly State<bool> _isLoading = new(false);
    private readonly State<Exception?> _error = new(null);
    private CancellationTokenSource? _work;
    private Task _loading = Task.CompletedTask;

    /// <summary>Initializes a new instance of the <see cref="LazyItems{T}"/> class.</summary>
    /// <param name="load">Reads the items. It begins on the UI thread, so what takes time there belongs into a <see cref="Task.Run(Action)"/>. The token says that nobody waits for them any more.</param>
    /// <exception cref="ArgumentNullException"><paramref name="load"/> is <see langword="null"/>.</exception>
    public LazyItems(Func<CancellationToken, Task<IReadOnlyList<T>>> load)
    {
        ArgumentNullException.ThrowIfNull(load);
        _load = load;
    }

    /// <summary>Gets the items. The list is empty until they are here. The app can change it later, such as after a message that a file has gone.</summary>
    public BindableList<T> Items { get; } = [];

    /// <summary>Gets whether the items are here.</summary>
    public bool IsLoaded => _isLoaded.Value;

    /// <summary>Gets whether they are on their way.</summary>
    public bool IsLoading => _isLoading.Value;

    /// <summary>Gets why they could not be read the last time, or <see langword="null"/>.</summary>
    public Exception? Error => _error.Value;

    /// <summary>Gets or sets how many trees show the items, or wait for them.</summary>
    internal int ViewerCount { get; set; }

    /// <summary>Reads the items when they are not here, also after an error. A tree does it for each item that somebody opens.</summary>
    /// <returns>A task that ends when they are here, or when that was not possible. It does not fail: <see cref="Error"/> has the reason.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public Task LoadAsync()
    {
        _isLoaded.VerifyAccess();
        return _isLoading.Peek() || (_isLoaded.Peek() && _error.Peek() is null) ? _loading : ReloadAsync();
    }

    /// <summary>Reads the items again. Those that are here stay until the new ones come, and after an error.</summary>
    /// <returns>A task as the one of <see cref="LoadAsync"/>.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public Task ReloadAsync()
    {
        _isLoaded.VerifyAccess();
        _work?.Cancel();
        return _loading = RunAsync(_work = new CancellationTokenSource());
    }

    /// <summary>Does not wait for the items any more. It does nothing when none are on their way.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Cancel()
    {
        _isLoaded.VerifyAccess();
        if (_work is { } work)
        {
            _work = null;
            _isLoading.Value = false;
            work.Cancel();
        }
    }

    /// <summary>A tree has closed the item. It does not wait any more when no other tree does.</summary>
    internal void CancelUnseen()
    {
        if (ViewerCount == 0)
        {
            Cancel();
        }
    }

    private async Task RunAsync(CancellationTokenSource work)
    {
        (_isLoading.Value, _error.Value) = (true, null);
        IReadOnlyList<T>? items = null;
        Exception? error = null;
        try
        {
            // Also items that are there at once come after the one who asks has done his work.
            await Task.Yield();
            items = await _load(work.Token) ?? throw new InvalidOperationException("The function has given back no items.");
        }
        catch (Exception exception)
        {
            error = exception;
        }

        if (!ReferenceEquals(work, _work))
        {
            // Nobody waits for them, or they were asked for again. Also a canceled one can have an answer.
            work.Dispose();
            return;
        }

        _work = null;
        work.Dispose();
        if (items is not null)
        {
            Items.Clear();
            Items.AddRange(items);
            _isLoaded.Value = true;
        }

        (_isLoading.Value, _error.Value) = (false, error);
    }
}
