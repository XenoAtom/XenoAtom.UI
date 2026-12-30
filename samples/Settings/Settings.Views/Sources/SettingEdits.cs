// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using Settings.Model;

namespace Settings.Sources;

/// <summary>What the sources of this app do with values that were set, by their paths.</summary>
internal static class SettingEdits
{
    /// <summary>Makes the values after a change.</summary>
    public static Dictionary<string, string> Apply(SettingsSchema schema, Dictionary<string, string> values, ReadOnlySpan<SettingEdit> edits, IReadOnlyList<string> passwords)
    {
        var result = new Dictionary<string, string>(values, StringComparer.Ordinal);
        foreach (var edit in edits)
        {
            // What stands in an entry goes with it.
            foreach (var path in result.Keys.Where(path => path.StartsWith($"{edit.Path}/", StringComparison.Ordinal)).ToArray())
            {
                result.Remove(path);
            }

            result.Remove(edit.Path);
            if (edit.Kind != SettingEditKind.Set)
            {
                continue;
            }

            if (edit.Value!.StartsWith('{'))
            {
                using var entry = JsonDocument.Parse(edit.Value);
                foreach (var member in entry.RootElement.EnumerateObject())
                {
                    result[SettingPath.Append(edit.Path, member.Name)] = SettingJson.Normalize(member.Value);
                }
            }
            else
            {
                result[edit.Path] = SettingJson.Normalize(edit.Value);
            }
        }

        // A password belongs to the values that it was written for.
        RemoveLost(schema.Root.Members, "");
        foreach (var node in schema.Root.Members.Where(static node => node.Shape == SettingShape.Dictionary))
        {
            foreach (var entry in result.Keys.Where(path => path.StartsWith($"{node.Name}/", StringComparison.Ordinal)).Select(SettingPath.GetParent).Distinct().ToArray())
            {
                RemoveLost(node.Members, entry);
            }
        }

        foreach (var path in passwords)
        {
            result[path] = SettingJson.Secret;
        }

        return result;

        void RemoveLost(IReadOnlyList<SettingNode> members, string parent)
        {
            foreach (var node in members.Where(static node => node.Shape == SettingShape.Secret))
            {
                if (node.BelongsTo.Any(name => values.GetValueOrDefault(GetPath(name)) != result.GetValueOrDefault(GetPath(name))))
                {
                    result.Remove(GetPath(node.Name));
                }
            }

            string GetPath(string name) => parent.Length == 0 ? name : SettingPath.Append(parent, name);
        }
    }

    /// <summary>Gets each value that counts, also the defaults.</summary>
    public static List<SettingValue> CreateValues(SettingsSchema schema, Dictionary<string, string> values)
    {
        var all = new List<SettingValue>();
        foreach (var node in schema.Root.Members)
        {
            if (node.Shape == SettingShape.Dictionary)
            {
                foreach (var key in values.Keys.Where(path => path.StartsWith($"{node.Name}/", StringComparison.Ordinal)).Select(SettingPath.GetParent).Distinct().Order(StringComparer.Ordinal))
                {
                    foreach (var member in node.Members)
                    {
                        Add(SettingPath.Append(key, member.Name), member);
                    }
                }
            }
            else
            {
                Add(node.Name, node);
            }
        }

        return all;

        void Add(string path, SettingNode node)
            => all.Add(values.TryGetValue(path, out var value) ? new SettingValue(path, value, SettingOrigin.Here) : new SettingValue(path, node.Default ?? SettingJson.Null, SettingOrigin.Default));
    }
}
