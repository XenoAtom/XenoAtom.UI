// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Files.Model;

/// <summary>Runs what waits for a disk. Each call has a thread of its own: a disk that does not answer would otherwise take the threads of the pool, and with them all others.</summary>
internal static class DiskThread
{
    public static Task<T> Run<T>(Func<T> read) => Task.Factory.StartNew(read, CancellationToken.None, TaskCreationOptions.LongRunning | TaskCreationOptions.DenyChildAttach, TaskScheduler.Default);

    /// <summary>Tells the UI thread something from another one. When the app has ended meanwhile, nobody wants to know it any more.</summary>
    public static void Tell<TState>(Dispatcher dispatcher, Action<TState> action, TState state)
    {
        try
        {
            dispatcher.Post(action, state);
        }
        catch (InvalidOperationException) when (!dispatcher.IsRunning)
        {
        }
    }

    /// <summary>Gets whether an exception comes from a disk, so that it is something for the user and no fault of the app.</summary>
    public static bool IsFromDisk(Exception exception)
        => exception is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException

            // .NET says this of a file that is longer than the disk allows, such as one of 4 GB on FAT32. A wrong argument of the app has its value with it.
            or ArgumentOutOfRangeException { ParamName: "value", ActualValue: null };
}
