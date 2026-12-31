// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI;

namespace Editor.Model;

/// <summary>The changes of the open folder against the last commit. It reads them only when somebody asks: the settings of a repository can name programs that git runs.</summary>
/// <param name="programs">The programs.</param>
/// <param name="folder">The path of the open folder.</param>
public sealed class GitChanges(IPrograms programs, string folder) : IDisposable
{
    // It locks nothing, asks for no password, starts no watcher, and takes each way as it is.
    private static readonly string[] s_first = ["--no-optional-locks", "--literal-pathspecs", "-c", "core.fsmonitor=false"];
    private static readonly Dictionary<string, string?> s_environment = new() { ["GIT_TERMINAL_PROMPT"] = "0", ["LC_ALL"] = "C" };

    private readonly CancellationTokenSource _end = new();
    private readonly State<GitStatus?> _status = new(null);
    private readonly State<string?> _error = new(null);
    private readonly State<bool> _isReading = new(false);
    private string? _prefix;
    private bool _isWanted;
    private Task _reading = Task.CompletedTask;

    /// <summary>Gets what git has said last, or <see langword="null"/> when nobody has asked, or when the folder is in no repository.</summary>
    public GitStatus? Status => _status.Value;

    /// <summary>Gets why there is no <see cref="Status"/>, or <see langword="null"/>.</summary>
    public string? Error => _error.Value;

    /// <summary>Gets whether git is asked now.</summary>
    public bool IsReading => _isReading.Value;

    /// <summary>Asks git. When it is asked already, it is asked once more afterwards, because something can have changed since.</summary>
    /// <returns>A task that ends when the newest state is there. It never fails.</returns>
    public Task RefreshAsync()
    {
        _isWanted = true;
        return _isReading.Peek() ? _reading : _reading = ReadAsync();
    }

    /// <summary>Gets the lines that are different in a file.</summary>
    /// <param name="change">The file.</param>
    /// <returns>The text of git, as in a patch. <see cref="Difference.Read"/> reads it.</returns>
    /// <exception cref="IOException">Git cannot say it.</exception>
    public async Task<string> GetDifferenceAsync(GitChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        string[] ways = change.OldWay is { } old ? [old, change.Way] : [change.Way];
        var result = await AskAsync(["diff", "--no-ext-diff", "--no-textconv", "--no-color", "--find-renames", "HEAD", "--", .. ways]);
        return result.ExitCode == 0 ? result.Text : throw new IOException(GetFault(result));
    }

    /// <inheritdoc/>
    public void Dispose() => _end.Cancel();

    private async Task ReadAsync()
    {
        _isReading.Value = true;
        try
        {
            while (_isWanted)
            {
                _isWanted = false;
                if (_prefix is null)
                {
                    var place = await AskAsync(["rev-parse", "--show-prefix"]);
                    if (place.ExitCode != 0)
                    {
                        (_status.Value, _error.Value) = (null, GetFault(place));
                        continue;
                    }

                    _prefix = place.Text.TrimEnd('\r', '\n');
                }

                var result = await AskAsync(["status", "--porcelain=v2", "--branch", "-z", "--untracked-files=all", "--", "."]);
                var hasAnswer = result.ExitCode == 0;
                (_status.Value, _error.Value) = (hasAnswer ? GitStatus.Parse(result.Text, _prefix) : null, hasAnswer ? null : GetFault(result));
            }
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            (_status.Value, _error.Value) = (null, exception.Message);
        }
        catch (OperationCanceledException)
        {
            // The folder was closed.
        }

        _isReading.Value = false;
    }

    private Task<ProgramResult> AskAsync(string[] arguments) => programs.ReadAsync(new ProgramCall("git", [.. s_first, .. arguments], folder) { Environment = s_environment }, _end.Token);

    private static string GetFault(ProgramResult result)
    {
        var line = result.Error.Split('\n')[0].Trim();
        return line.StartsWith("fatal: not a git repository", StringComparison.Ordinal) ? "This folder is in no repository of git"
            : line.StartsWith("fatal: ", StringComparison.Ordinal) ? line["fatal: ".Length..]
            : line.Length > 0 ? line : "Git gives no answer";
    }
}
