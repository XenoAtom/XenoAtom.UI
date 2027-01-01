// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace XenoAtom.UI.Docs.Tests;

/// <summary>Compiles all methods of the packages and reads the machine code. <see cref="StartupHook"/> is the other half, in processes of its own.</summary>
[TestClass]
public sealed class MachineCodeTests
{
    // One process needs 8 seconds.
    private const int ProcessCount = 4;

    [TestMethod]
    [ArchitectureCondition(TestArchitectures.Arm64, IgnoreMessage = "Only the compiler for ARM64 makes such an address.")]
    public async Task NoField_IsClearedThroughAnAddressThatTheCollectorDoesNotKnow()
    {
        var found = await Task.WhenAll(Enumerable.Range(0, ProcessCount).Select(ReadPartAsync));
        var errors = found.SelectMany(places => places).Distinct().Order().ToArray();
        Assert.IsEmpty(errors, $"Clear these fields with FieldHelper.Clear, which says why. The offset is the one in the object:\n{string.Join('\n', errors)}");
    }

    [TestMethod]
    public void AnAddressThatTheCollectorDoesNotKnow_IsFound()
    {
        const string listing = """
            ; Assembly listing for method A:B():this (FullOpts)
            G_M1_IG01:                ;; offset=0x0000
                        add     x3, x19, #888
                        movi    v16.16b, #0
                        stp     q16, q16, [x3]
                        stp     q16, q16, [x3, #0x20]
                        mov     x3, #0x9C48
                        add     x3, x0, x3
                        stp     xzr, xzr, [x3]
                        add     x1, x20, #252
                        stp     xzr, xzr, [x1]
                        add     x1, x20, #400
                        movi    v16.16b, #0
                        stp     q16, q16, [x1]
                        stp     q16, q16, [x1, #0x20]
                        stp     q16, q16, [x1, #0x40]
                        stp     q16, q16, [x1, #0x60]
                        add     x3, x2, #1,  LSL #12
                        stp     xzr, xzr, [x3]
                        add     x3, x2, #260
                        str     xzr, [x3]
                        strh    wzr, [x3, #0x08]
                        add     x3, x2, #264
                        str     xzr, [x3]
                        stur    xzr, [x3, #0x07]
            ; Assembly listing for method A:RightOnes():this (FullOpts)
                        add     x3, x19, #244
                        stp     xzr, xzr, [x3]
                        add     x3, x19, #504
                        stp     xzr, xzr, [x3]
                        add     x3, x19, #888
                        stp     x1, x2, [x3]
                        add     x3, fp, #888
                        stp     xzr, xzr, [x3]
                        add     x0, x19, #888
                        bl      CORINFO_HELP_MEMZERO
                        add     x3, x2, #264
                        str     xzr, [x3]
                        str     wzr, [x3, #0x08]
            """;
        string[] expected =
        [
            "A:B():this: 64 bytes at 888", "A:B():this: 16 bytes at 40008", "A:B():this: 16 bytes at 252", "A:B():this: 128 bytes at 400", "A:B():this: 16 bytes at 4096",
            "A:B():this: 10 bytes at 260", "A:B():this: 15 bytes at 264",
        ];
        Assert.AreSequenceEqual(expected, FindHiddenAddresses(new StringReader(listing)));
    }

    private static async Task<List<string>> ReadPartAsync(int part)
    {
        var self = typeof(MachineCodeTests).Assembly.Location;
        var start = new ProcessStartInfo("dotnet", [self]) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var other in start.Environment.Keys.Where(static name => name.StartsWith("DOTNET_Jit", StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            // Somebody looks at the machine code of something else, perhaps in another form.
            start.Environment.Remove(other);
        }

        start.Environment["DOTNET_STARTUP_HOOKS"] = self;
        start.Environment[StartupHook.PartVariable] = string.Create(CultureInfo.InvariantCulture, $"{part}/{ProcessCount}");
        start.Environment["DOTNET_JitDisasm"] = "XenoAtom.UI.*:*";
        start.Environment["DOTNET_TieredCompilation"] = "0"; // Each method is compiled once, with all optimizations
        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var places = await Task.Run(() => FindHiddenAddresses(process.StandardOutput));
        await process.WaitForExitAsync();
        Assert.AreEqual(0, process.ExitCode, await error);

        // It is the last method, so the listing is complete.
        Assert.AreEqual(1, places.RemoveAll(place => place.Contains(nameof(FaultyExample), StringComparison.Ordinal)), $"The code of a known place is not found. {await error}");
        return places;
    }

    // The JIT writes the code in one of these ways.
    //   add x1, x20, #796 | stp xzr, xzr, [x1]
    //   add x3, x19, #888 | movi v16.16b, #0 | stp q16, q16, [x3] | stp q16, q16, [x3, #0x20]
    //   mov x3, #0x9C48 | add x3, x19, x3 | stp xzr, xzr, [x3]
    //   add x3, x19, #1, LSL #12 | str xzr, [x3] | strh wzr, [x3, #0x08]
    private static List<string> FindHiddenAddresses(TextReader listing)
    {
        var places = new List<string>();
        var (method, address, zero) = ("", "", "");
        var (offset, size) = (0, 0);
        var number = (Register: "", Value: 0);
        while (listing.ReadLine() is { } line)
        {
            var text = line.AsSpan().Trim();
            var end = text.IndexOf(' ') is >= 0 and var space ? space : text.Length;
            var name = text[..end];
            var rest = text[end..].TrimStart();
            if (address.Length > 0)
            {
                if (name is "movi" && size == 0)
                {
                    zero = $"q{rest[1..rest.IndexOf('.')]}";
                    continue;
                }

                if (name is "stp" or "str" or "stur" or "strh" or "sturh" or "strb" or "sturb" && GetEndOfZeros(name, rest, address, zero) is > 0 and var last)
                {
                    size = Math.Max(size, last);
                    continue;
                }

                if (size > 0 && NeedsAddress(offset, size))
                {
                    places.Add(string.Create(CultureInfo.InvariantCulture, $"{method}: {size} bytes at {offset}"));
                }

                address = "";
            }

            const string Header = "; Assembly listing for method ";
            if (text.StartsWith(Header))
            {
                method = text[Header.Length..text.LastIndexOf(" (")].ToString();
            }
            else if (name is "mov" or "movz" && rest.IndexOf(", #") is > 0 and var comma)
            {
                number = TryReadNumber(rest[(comma + 3)..], out var value) ? (rest[..comma].ToString(), value) : default;
            }
            else if (name is "add" && rest.ToString().Split(',', StringSplitOptions.TrimEntries) is [['x', ..] target, ['x', ..], var by, .. var shift])
            {
                if (by.StartsWith('#') ? TryReadNumber(by.AsSpan(1), out offset) && shift is [] or ["LSL #12"] : by == target && by == number.Register && shift is [])
                {
                    (address, size, zero) = (target, 0, "xzr");
                    offset = by == target ? number.Value : shift is [] ? offset : offset << 12;
                }
            }
        }

        return places;
    }

    /// <summary>Gets whether the JIT makes an address of its own to clear a field, because one of the stores cannot reach its place from the start of the object.</summary>
    /// <remarks>It plans them as <c>InitBlockUnrollHelper</c> of its <c>codegenarmarch.cpp</c> does, with registers of 8 bytes. Other addresses are references that the collector knows.</remarks>
    private static bool NeedsAddress(int offset, int size)
    {
        var (place, end, aligned) = (offset, offset + size, (offset + 7) & ~7);
        var isBehind = end - aligned >= 16;
        if (isBehind)
        {
            // Pairs of registers, and before them what is not aligned
            place = aligned + ((end - aligned) & ~15);
            if (place - 16 > 504 || (offset != aligned && !Reaches(offset, GetWidth(aligned - offset))))
            {
                return true;
            }
        }

        for (; end - place >= 8; place += 8)
        {
            if (!Reaches(place, 8))
            {
                return true;
            }

            isBehind = true;
        }

        if (!isBehind)
        {
            var width = GetWidth(size) is var wide && wide > size ? wide / 2 : wide;
            if (!Reaches(place, width))
            {
                return true;
            }

            place += width;
        }

        // The last one can write zeros again that are there already.
        return place < end && !Reaches(end - GetWidth(end - place), GetWidth(end - place));

        static int GetWidth(int count) => (int)BitOperations.RoundUpToPowerOf2((uint)count);

        static bool Reaches(int place, int width) => place <= 255 || (place % width == 0 && place / width <= 4095);
    }

    /// <summary>Gets how far zeros go that are written from an address, or 0 when it writes something else.</summary>
    private static int GetEndOfZeros(ReadOnlySpan<char> name, ReadOnlySpan<char> operands, string address, string zero)
    {
        var parts = operands.ToString().Split(", ");
        var place = Array.FindIndex(parts, part => part.StartsWith('['));
        if (place < 1 || parts[place].Trim('[', ']') != address || parts.Length > place + 2)
        {
            return 0;
        }

        var end = 0;
        if (place + 1 < parts.Length && !(parts[place + 1] is ['#', .. var number, ']'] && TryReadNumber(number, out end)))
        {
            return 0;
        }

        foreach (var value in parts.AsSpan(0, place))
        {
            if (value != zero && value is not ("xzr" or "wzr"))
            {
                return 0;
            }

            end += name[^1] switch { 'b' => 1, 'h' => 2, _ => value[0] switch { 'q' => 16, 'x' => 8, _ => 4 } };
        }

        return end;
    }

    private static bool TryReadNumber(ReadOnlySpan<char> text, out int number)
        => text.StartsWith("0x") ? int.TryParse(text[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out number) : int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);

    /// <summary>A class as large as a control, which clears a field without <c>FieldHelper</c>. Nothing calls it.</summary>
    internal sealed class FaultyExample
    {
        public Room Before;
        public (double X, double Y)? Place;

        public void Forget() => (Before, Place) = (default, null);

        [InlineArray(600)]
        public struct Room
        {
            private byte _first;
        }
    }
}
