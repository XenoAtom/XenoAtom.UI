// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Net.Sockets;

namespace XenoAtom.UI.Mcp;

/// <summary>The file behind a pipe on macOS and Linux, where a pipe is a socket. .NET removes it when the pipe is disposed, which a process that ends does not wait for.</summary>
internal static class PipeFile
{
    private const string Prefix = "xaui-";

    /// <summary>Gets a name for a pipe that nobody else has.</summary>
    public static string CreateName() => Prefix + Guid.NewGuid().ToString("N");

    /// <summary>Gets the path of the file, or <see langword="null"/> when there is none on this system or no endpoint has given the name.</summary>
    public static string? Find(string pipe)
        => !OperatingSystem.IsWindows() && pipe.StartsWith(Prefix, StringComparison.Ordinal) && Guid.TryParseExact(pipe.AsSpan(Prefix.Length), "N", out _)
            ? Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + pipe)
            : null;

    /// <summary>Removes the file of a pipe that this process has closed.</summary>
    public static void Delete(string pipe)
    {
        if (Find(pipe) is { } path)
        {
            RunningApp.Delete(path);
        }
    }

    /// <summary>Removes the file that another process has left. When somebody still listens, it stays.</summary>
    public static void DeleteLeft(string pipe)
    {
        if (Find(pipe) is not { } path || !File.Exists(path))
        {
            return;
        }

        try
        {
            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified) { Blocking = false };
            socket.Connect(new UnixDomainSocketEndPoint(path));
        }
        catch (SocketException exception) when (exception.SocketErrorCode == SocketError.ConnectionRefused)
        {
            RunningApp.Delete(path);
        }
        catch (Exception exception) when (exception is SocketException or ArgumentException)
        {
            // Nobody knows whether it is used.
        }
    }
}
