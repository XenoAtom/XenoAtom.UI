// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Sdl;

/// <summary>The dialogs of the system for files, through SDL. On Linux this is the portal of the desktop, or the program <c>zenity</c>.</summary>
/// <param name="requests">What waits for the window thread.</param>
/// <param name="wake">Wakes the window thread.</param>
internal sealed unsafe class SdlDialogs(WindowThreadRequests requests, Action wake) : IPlatformDialogs
{
    // How often the window thread looks for the answer of the portal. SDL reads the bus only when it looks for events, and by itself this is each 3 seconds.
    private static readonly TimeSpan s_portalInterval = TimeSpan.FromMilliseconds(50);

    // SDL gives back a number and not an object: one of its ways calls twice when there is no memory, and another one never.
    private static readonly ConcurrentDictionary<nint, Question> s_open = new();
    private static long s_lastNumber;

    public ValueTask<FileList> ShowAsync(FileDialogRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Owner is not SdlWindow owner)
        {
            // Without a window, macOS runs a loop of its own in which no window draws.
            throw new ArgumentException("A dialog needs a window of this platform.", nameof(request));
        }

        if (OperatingSystem.IsWindows() && s_open.Values.Any(question => question.IsOf(owner)))
        {
            // SDL cannot close a dialog there, so one that was canceled is still open. The window takes no input until the user has closed it.
            return new ValueTask<FileList>(FileList.Empty);
        }

        var question = new Question(requests, wake, owner, request.Filters);
        var number = (nint)Interlocked.Increment(ref s_lastNumber);
        s_open[number] = question;
        var properties = SDL_CreateProperties();
        try
        {
            SDL_SetPointerProperty(properties, SDL_PROP_FILE_DIALOG_WINDOW_POINTER, (void*)owner.NativeWindow.Handle);
            SDL_SetPointerProperty(properties, SDL_PROP_FILE_DIALOG_FILTERS_POINTER, question.Filters);
            SDL_SetNumberProperty(properties, SDL_PROP_FILE_DIALOG_NFILTERS_NUMBER, request.Filters.Length);
            SDL_SetBooleanProperty(properties, SDL_PROP_FILE_DIALOG_MANY_BOOLEAN, request.AllowsSeveral);
            if (GetLocation(request, OperatingSystem.IsMacOS()) is { } location)
            {
                SDL_SetStringProperty(properties, SDL_PROP_FILE_DIALOG_LOCATION_STRING, location);
            }

            if (request.Title is { } title)
            {
                SDL_SetStringProperty(properties, SDL_PROP_FILE_DIALOG_TITLE_STRING, title);
            }

            var type = request.Kind switch
            {
                FileDialogKind.Save => SDL_FileDialogType.SDL_FILEDIALOG_SAVEFILE,
                FileDialogKind.Folder => SDL_FileDialogType.SDL_FILEDIALOG_OPENFOLDER,
                _ => SDL_FileDialogType.SDL_FILEDIALOG_OPENFILE,
            };

            // The answer can come before this returns.
            SDL_ShowFileDialogWithProperties(type, new(&OnAnswer), (void*)number, properties);
        }
        finally
        {
            SDL_DestroyProperties(properties);
        }

        question.Begin(cancellationToken);
        return new ValueTask<FileList>(question.Task);
    }

    /// <summary>Gets where the dialog begins, as SDL reads it: a folder ends with a separator, and a name comes after its last one.</summary>
    internal static string? GetLocation(FileDialogRequest request, bool isMacOS)
    {
        var folder = request.StartFolder?.Path;
        if (request is not { Kind: FileDialogKind.Save, SuggestedName: { Length: > 0 } name })
        {
            return folder is null || Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar;
        }

        // The title of a document can have each character, and a separator would lead into another folder.
        foreach (var c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '-');
        }

        // macOS would take the folder in which the program has started.
        folder ??= isMacOS ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : null;
        return folder is null ? name : Path.Combine(folder, name);
    }

    /// <summary>Gets the endings as SDL reads them, such as <c>png;jpg</c>.</summary>
    internal static string GetPattern(FileDialogFilter filter)
        => filter.Extensions.IsDefaultOrEmpty ? "*" : string.Join(';', filter.Extensions.Select(static extension => extension.TrimStart('*').TrimStart('.') is { Length: > 0 } ending ? ending : "*"));

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnAnswer(void* number, byte** files, int filter)
    {
        // It comes on any thread, and the error of SDL is only for this one.
        if (s_open.TryRemove((nint)number, out var question))
        {
            question.Answer(files);
        }
    }

    /// <summary>A dialog that is open.</summary>
    private sealed class Question : TaskCompletionSource<FileList>
    {
        private readonly WindowThreadRequests _requests;
        private readonly Action _wake;
        private readonly SdlWindow _owner;
        private readonly int _filterCount;
        private readonly Lock _lock = new();
        private ITimer? _timer;
        private CancellationTokenRegistration _cancellation;
        private bool _isAnswered;

        public Question(WindowThreadRequests requests, Action wake, SdlWindow owner, ImmutableArray<FileDialogFilter> filters) : base(TaskCreationOptions.RunContinuationsAsynchronously)
        {
            (_requests, _wake, _owner, _filterCount) = (requests, wake, owner, filters.Length);
            if (filters.Length > 0)
            {
                // SDL reads them until it answers.
                Filters = (SDL_DialogFileFilter*)NativeMemory.AllocZeroed((nuint)filters.Length, (nuint)sizeof(SDL_DialogFileFilter));
                for (var i = 0; i < filters.Length; i++)
                {
                    Filters[i].name = (byte*)Marshal.StringToCoTaskMemUTF8(filters[i].Name);
                    Filters[i].pattern = (byte*)Marshal.StringToCoTaskMemUTF8(GetPattern(filters[i]));
                }
            }
        }

        public SDL_DialogFileFilter* Filters { get; }

        /// <summary>Gets whether a window shows this dialog.</summary>
        public bool IsOf(SdlWindow window) => ReferenceEquals(window, _owner);

        /// <summary>SDL has shown the dialog, and can have the answer already.</summary>
        public void Begin(CancellationToken cancellationToken)
        {
            lock (_lock)
            {
                if (_isAnswered)
                {
                    return;
                }

                if (OperatingSystem.IsLinux())
                {
                    _timer = TimeProvider.System.CreateTimer(static wake => ((Action)wake!)(), _wake, s_portalInterval, s_portalInterval);
                }
                else if (OperatingSystem.IsMacOS())
                {
                    _owner.SystemDialog = CloseOnMacOS;
                }
            }

            // Not in the lock: it can call at once. A dialog of Windows or Linux stays, because SDL cannot close it.
            var cancellation = cancellationToken.Register(() =>
            {
                if (OperatingSystem.IsMacOS())
                {
                    // The dialog has perhaps ended until then, and the window can show another one.
                    _ = _requests.Ask(CloseOnMacOS, CancellationToken.None);
                }

                lock (_lock)
                {
                    // Nobody waits any more. The portal of Linux can keep its answer forever.
                    _timer?.Dispose();
                }

                TrySetCanceled(cancellationToken);
            });
            lock (_lock)
            {
                _cancellation = cancellation;
                if (!_isAnswered)
                {
                    return;
                }
            }

            cancellation.Dispose();
        }

        public void Answer(byte** files)
        {
            var error = files is null ? SDL_GetError() : null;
            CancellationTokenRegistration cancellation;
            lock (_lock)
            {
                _isAnswered = true;
                _timer?.Dispose();
                cancellation = _cancellation;
            }

            cancellation.Unregister();
            for (var i = 0; i < _filterCount; i++)
            {
                Marshal.FreeCoTaskMem((nint)Filters[i].name);
                Marshal.FreeCoTaskMem((nint)Filters[i].pattern);
            }

            NativeMemory.Free(Filters);
            if (files is null)
            {
                TrySetException(new IOException($"The system cannot show the dialog: {error}"));
                return;
            }

            var paths = new List<string>();
            for (; *files is not null; files++)
            {
                if (Marshal.PtrToStringUTF8((nint)(*files)) is { Length: > 0 } path)
                {
                    paths.Add(path);
                }
            }

            TrySetResult(paths.Count == 0 ? FileList.Empty : new FileList(paths));
        }

        /// <summary>The window closes. SDL writes into it when the dialog ends, so the dialog has to end before it.</summary>
        /// <returns>Whether it has ended.</returns>
        private bool CloseOnMacOS()
        {
            if (OperatingSystem.IsMacOS() && !Volatile.Read(ref _isAnswered) && !_owner.IsDisposed)
            {
                MacDialogs.Cancel(_owner.NativeWindow);
            }

            return Volatile.Read(ref _isAnswered);
        }
    }
}
