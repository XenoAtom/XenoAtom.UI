// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Terminal;

namespace Videos;

/// <summary>Writes lines to the terminal.</summary>
internal static class Log
{
    public static void Info(string text) => Terminal.WriteMarkupLine($"[dim]•[/] {Escape(text)}");

    public static void Done(string text) => Terminal.WriteMarkupLine($"[green]✓[/] {Escape(text)}");

    public static void Warn(string text) => Terminal.WriteMarkupLine($"[yellow]![/] {Escape(text)}");

    public static void Error(string text) => Terminal.WriteMarkupLine($"[red]✗[/] {Escape(text)}");

    private static string Escape(string text) => text.Replace("[", "[[", StringComparison.Ordinal).Replace("]", "]]", StringComparison.Ordinal);
}
