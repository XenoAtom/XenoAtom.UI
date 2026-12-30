// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.JsonRpc;

namespace XenoAtom.UI.Mcp;

/// <summary>Reads what an application sends in several parts, for the tools and for a test.</summary>
internal static class InspectedAppReader
{
    private const int MaxPictureBytes = 32 * 1024 * 1024;

    /// <summary>Reads all pages of a tree.</summary>
    /// <returns>The first page, and the nodes of all.</returns>
    /// <exception cref="JsonRpcException">The application has refused, or is gone.</exception>
    public static Task<(NodePage First, List<NodeInfo> Nodes)> ReadTreeAsync(this IInspectedApp app, TreeQuery query, CancellationToken cancellationToken)
    {
        return ReadPagesAsync(async () =>
        {
            var first = await app.GetTreeAsync(query, cancellationToken).ConfigureAwait(false);
            var nodes = new List<NodeInfo>(first.Nodes);
            while (nodes.Count < first.Total)
            {
                var next = await app.GetTreeAsync(query with { Snapshot = first.Snapshot, Skip = nodes.Count }, cancellationToken).ConfigureAwait(false);
                if (next.Nodes.Count == 0)
                {
                    break;
                }

                nodes.AddRange(next.Nodes);
            }

            return (first, nodes);
        });
    }

    /// <summary>Reads the details of a node with all pages of its properties.</summary>
    /// <returns>The first page, with the properties of all.</returns>
    /// <exception cref="JsonRpcException">The application has refused, or is gone.</exception>
    public static Task<DetailPage> ReadDetailsAsync(this IInspectedApp app, string node, CancellationToken cancellationToken)
    {
        return ReadPagesAsync(async () =>
        {
            var first = await app.GetDetailsAsync(new DetailQuery(node), cancellationToken).ConfigureAwait(false);
            var properties = new List<PropertyInfo>(first.Properties);
            while (properties.Count < first.TotalProperties)
            {
                var next = await app.GetDetailsAsync(new DetailQuery(node, first.Snapshot, properties.Count), cancellationToken).ConfigureAwait(false);
                if (next.Properties.Count == 0)
                {
                    break;
                }

                properties.AddRange(next.Properties);
            }

            return first with { Properties = properties };
        });
    }

    /// <summary>An app keeps only a few snapshots. When other calls at the same time push out the one that is read, it is read again.</summary>
    public static async Task<T> ReadPagesAsync<T>(Func<Task<T>> read)
    {
        const int Attempts = 5;
        for (var i = 1; ; i++)
        {
            try
            {
                return await read().ConfigureAwait(false);
            }
            catch (JsonRpcException exception) when (exception.Code == InspectedAppErrors.Expired && i < Attempts)
            {
                // Again from the start.
            }
        }
    }

    /// <summary>Reads all parts of a picture.</summary>
    /// <returns>The PNG, and what it shows.</returns>
    /// <exception cref="InvalidDataException">The application has sent something else than it said, or the picture is too large.</exception>
    /// <exception cref="JsonRpcException">The application has refused, or is gone.</exception>
    public static async Task<(byte[] Data, CaptureInfo Info)> ReadPictureAsync(this IInspectedApp app, CaptureRequest request, CancellationToken cancellationToken)
    {
        CaptureInfo? info = null;
        byte[] data = [];
        var length = 0;
        await foreach (var part in app.CaptureAsync(request, cancellationToken).ConfigureAwait(false))
        {
            if (part.Info is not null)
            {
                info = part.Info;
                data = info.Length is >= 0 and <= MaxPictureBytes ? new byte[info.Length] : throw new InvalidDataException("The picture is too large. Ask for a node, a region or a smaller scale.");
            }

            if (part.Data.Length > data.Length - length)
            {
                throw new InvalidDataException("The app has sent more than it said. Try again.");
            }

            part.Data.CopyTo(data.AsMemory(length));
            length += part.Data.Length;
        }

        return info is not null && length == data.Length ? (data, info) : throw new InvalidDataException("The app has sent only a part of the picture. Try again.");
    }
}
