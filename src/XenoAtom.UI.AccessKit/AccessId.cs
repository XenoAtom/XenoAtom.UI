// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.AccessKit;

/// <summary>
/// The numbers of the nodes for AccessKit. One says which visual it is and which time that this visual is in a window, so a request that comes late finds nobody else.
/// </summary>
/// <remarks>Bits 0 to 30 have the number of the visual, 31 to 50 the version, 51 to 62 the part of a text, or what the choice of a combo box is told with, plus one, and bit 63 is set for an announcement.</remarks>
internal static class AccessId
{
    /// <summary>The largest number of parts that a text can have.</summary>
    public const int MaxRuns = (1 << 12) - 1;

    private const int VersionShift = 31;
    private const int RunShift = 51;
    private const int VersionMask = (1 << (RunShift - VersionShift)) - 1;
    private const ulong Announcement = 1UL << 63;

    public static ulong Get(NodeRef node) => (uint)node.Number | ((ulong)(node.Version & VersionMask) << VersionShift);

    public static ulong GetRun(ulong node, int run) => node | ((ulong)(run + 1) << RunShift);

    public static ulong GetAnnouncement(int number) => Announcement | (uint)number;

    /// <summary>Gets the visual of a node, also for a part of its text, or none for an announcement.</summary>
    public static NodeRef GetNode(ulong id) => (id & Announcement) != 0 ? default : new NodeRef((int)(id & int.MaxValue), (int)(id >> VersionShift) & VersionMask);

    /// <summary>Gets the part of a text, or -1 for a node that is none.</summary>
    public static int GetRun(ulong id) => (id & Announcement) != 0 ? -1 : (int)(id >> RunShift) - 1;
}
