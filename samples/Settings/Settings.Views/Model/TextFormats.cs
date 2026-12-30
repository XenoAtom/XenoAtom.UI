// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Settings.Model;

/// <summary>What a text of a setting can be. The view checks it while somebody writes, and the source has the last word.</summary>
public enum TextFormat
{
    /// <summary>Any text, also one of a format that this version does not know.</summary>
    Any,

    /// <summary>An address, such as <c>192.168.1.1</c> or <c>fd00::1</c>.</summary>
    IPAddress,

    /// <summary>An address of IPv4.</summary>
    IPv4Address,

    /// <summary>The address of a machine with the length of its network, such as <c>192.168.1.50/24</c>.</summary>
    IPv4Prefix,

    /// <summary>A name or an address, with or without a port.</summary>
    HostAndPort,

    /// <summary>The address of a network card, such as <c>52:54:00:12:34:56</c>.</summary>
    HardwareAddress,

    /// <summary>The name of a machine, such as <c>lab-machine</c>.</summary>
    MachineName,

    /// <summary>The name of a time zone, such as <c>Europe/Paris</c>.</summary>
    TimeZone,
}

/// <summary>Reads the texts of a <see cref="TextFormat"/>, in the same way as the services of Melody.</summary>
public static class TextFormats
{
    /// <summary>Gets the format that a schema names.</summary>
    /// <param name="name">The name, or <see langword="null"/>.</param>
    /// <returns>The format, or <see cref="TextFormat.Any"/> for a name that this version does not know.</returns>
    public static TextFormat Parse(string? name) => Enum.TryParse(name, out TextFormat format) && Enum.IsDefined(format) && name![0] is >= 'A' and <= 'Z' ? format : TextFormat.Any;

    /// <summary>Checks a text and gets the usual spelling of its value.</summary>
    /// <param name="format">The format.</param>
    /// <param name="text">The text. Spaces around it are left out, except for <see cref="TextFormat.Any"/>.</param>
    /// <returns>The usual spelling, or <see langword="null"/> when the text does not have the format.</returns>
    public static string? Normalize(TextFormat format, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var value = format == TextFormat.Any ? text : text.Trim();
        return format switch
        {
            TextFormat.Any => value,
            TextFormat.IPAddress => (ParseIPv4(value) ?? ParseIPv6(value))?.ToString(),
            TextFormat.IPv4Address => ParseIPv4(value)?.ToString(),
            TextFormat.IPv4Prefix => NormalizePrefix(value),
            TextFormat.HostAndPort => NormalizeHostAndPort(value),
            TextFormat.HardwareAddress => NormalizeHardwareAddress(value),
            TextFormat.MachineName => IsMachineName(value.ToLowerInvariant()) ? value.ToLowerInvariant() : null,
            TextFormat.TimeZone => IsTimeZone(value) ? value : null,
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };
    }

    // .NET also takes 10.1 and 0x0a.0.0.1.
    private static IPAddress? ParseIPv4(string text) => IPAddress.TryParse(text, out var address) && address.AddressFamily == AddressFamily.InterNetwork && address.ToString() == text ? address : null;

    // .NET also takes brackets, a port and the name of a card.
    private static IPAddress? ParseIPv6(string text)
        => text.Contains(':') && text.All(static c => char.IsAsciiHexDigit(c) || c is ':' or '.') && IPAddress.TryParse(text, out var address) && address.AddressFamily == AddressFamily.InterNetworkV6 ? address : null;

    private static string? NormalizePrefix(string text)
        => text.Split('/') is [var first, var second] && ParseIPv4(first) is { } address && TryParseNumber(second, 32, out var length) && IsMachine(address.GetAddressBytes(), length)
            ? string.Create(CultureInfo.InvariantCulture, $"{address}/{length}")
            : null;

    /// <summary>Gets whether one machine can have an address. The first and the last one of a network stand for all of it.</summary>
    private static bool IsMachine(byte[] address, int length)
    {
        // Not 0.x.x.x, not the machine itself, and below the addresses of groups.
        if (address[0] is 0 or 127 or >= 224)
        {
            return false;
        }

        var value = ((uint)address[0] << 24) | ((uint)address[1] << 16) | ((uint)address[2] << 8) | address[3];
        var mask = length == 32 ? 0 : uint.MaxValue >> length;
        return length >= 31 || ((value & mask) != 0 && (value & mask) != mask);
    }

    private static string? NormalizeHostAndPort(string text)
    {
        string host;
        string? port = null;
        if (text.StartsWith('['))
        {
            var end = text.IndexOf(']');
            if (end < 0 || (end + 1 < text.Length && text[end + 1] != ':') || NormalizeIPv6(text[1..end]) is not { } address)
            {
                return null;
            }

            host = address;
            port = end + 1 < text.Length ? text[(end + 2)..] : null;
        }
        else if (text.Count(':') > 1)
        {
            // Without brackets, an address of IPv6 has no port.
            return NormalizeIPv6(text);
        }
        else
        {
            var colon = text.IndexOf(':');
            host = (colon < 0 ? text : text[..colon]).ToLowerInvariant();
            port = colon < 0 ? null : text[(colon + 1)..];
            if (!IsHostName(host))
            {
                return null;
            }
        }

        return port is null ? host : !TryParseNumber(port, ushort.MaxValue, out var number) ? null : string.Create(CultureInfo.InvariantCulture, $"{(host.Contains(':') ? $"[{host}]" : host)}:{number}");
    }

    /// <summary>Gets the usual spelling of an address of IPv6. One that counts only on one cable has the name of the card behind it, as in <c>fe80::1%eth0</c>.</summary>
    private static string? NormalizeIPv6(string text)
    {
        var percent = text.IndexOf('%');
        if (percent < 0)
        {
            return ParseIPv6(text)?.ToString();
        }

        var card = text[(percent + 1)..];
        return card.Length is > 0 and <= 15 && card.All(static c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_') && ParseIPv6(text[..percent]) is { } address ? $"{address}%{card}" : null;
    }

    private static bool IsHostName(string name)
        => name.Length is > 0 and <= 253 && name[0] is not ('.' or '-') && !name.Contains("..", StringComparison.Ordinal) && name.All(static c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_');

    private static string? NormalizeHardwareAddress(string text)
    {
        // Windows writes hyphens.
        var value = text.Replace('-', ':').ToLowerInvariant();
        var parts = value.Split(':');
        return parts.Length == 6 && parts.All(static part => part.Length == 2 && part.All(char.IsAsciiHexDigit)) ? value : null;
    }

    // Each machine is localhost for itself, so this is no name.
    private static bool IsMachineName(string name)
        => name.Length is > 0 and <= 63 && name[0] != '-' && name[^1] != '-' && name != "localhost" && name.All(static c => char.IsAsciiLetterOrDigit(c) || c == '-');

    private static bool IsTimeZone(string name)
        => name.Length is > 0 and <= 64 && name.Split('/').All(static part => part.Length > 0 && char.IsAsciiLetter(part[0]) && part.All(static c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '+'));

    private static bool TryParseNumber(string text, int maximum, out int number) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number >= 1 && number <= maximum;
}
