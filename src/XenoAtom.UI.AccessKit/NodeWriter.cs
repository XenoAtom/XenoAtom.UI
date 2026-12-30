// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Accessibility;
using static XenoAtom.Interop.accesskit;

namespace XenoAtom.UI.AccessKit;

/// <summary>Makes the nodes of AccessKit. It only copies: what is said about a node is decided in <see cref="AccessTree"/>.</summary>
internal static class NodeWriter
{
    /// <summary>Makes an update. AccessKit owns it and all that is in it.</summary>
    public static accesskit_tree_update Write(AccessUpdate update)
    {
        var result = accesskit_tree_update_with_capacity_and_focus((nuint)update.Nodes.Count, update.Focus);
        if (update.IsWhole)
        {
            var info = accesskit_tree_info_new(update.Root);
            accesskit_tree_info_set_toolkit_name(info, "XenoAtom.UI");
            accesskit_tree_update_set_tree_info(result, info);
        }

        foreach (var node in update.Nodes)
        {
            accesskit_tree_update_push_node(result, node.Id, Write(node));
        }

        return result;
    }

    public static accesskit_rect Convert(RectF64 rect) => new() { x0 = rect.Left, y0 = rect.Top, x1 = rect.Right, y1 = rect.Bottom };

    private static accesskit_node Write(AccessNode node)
    {
        var result = accesskit_node_new(node.Role);
        if (!node.Children.IsEmpty)
        {
            accesskit_node_set_children(result, node.Children.AsSpan());
        }

        WriteTexts(result, node);
        WriteStates(result, node);
        WriteSet(result, node);
        if (node.Bounds is { } bounds)
        {
            // The one of the window has pixels around it, and the others have the node around them.
            accesskit_node_set_transform(result, node.Scale != 1 ? accesskit_affine_scale(node.Scale) : accesskit_affine_translate(new accesskit_vec2 { x = bounds.Left, y = bounds.Top }));
            accesskit_node_set_bounds(result, new accesskit_rect { x1 = bounds.Width, y1 = bounds.Height });
        }

        for (var actions = node.Actions; actions != 0; actions &= actions - 1)
        {
            accesskit_node_add_action(result, (accesskit_action)System.Numerics.BitOperations.TrailingZeroCount(actions));
        }

        return result;
    }

    private static void WriteTexts(accesskit_node result, AccessNode node)
    {
        if (node.Label is { } label)
        {
            accesskit_node_set_label(result, label);
        }

        if (node.Value is { } value)
        {
            accesskit_node_set_value(result, value);
        }

        if (node.Description is { } description)
        {
            accesskit_node_set_description(result, description);
        }

        if (node.Selection is { } selection)
        {
            accesskit_node_set_text_selection(result, selection);
        }

        if (node.Run is { } run)
        {
            accesskit_node_set_value(result, run.Text);
            accesskit_node_set_character_lengths(result, run.Lengths);
            accesskit_node_set_word_starts(result, run.WordStarts);
            if (node.NextOnLine is { } next)
            {
                accesskit_node_set_next_on_line(result, next);
            }

            if (node.PreviousOnLine is { } previous)
            {
                accesskit_node_set_previous_on_line(result, previous);
            }
        }
    }

    private static void WriteStates(accesskit_node result, AccessNode node)
    {
        if (node.Toggled is { } toggled)
        {
            accesskit_node_set_toggled(result, toggled);
        }

        if (node.IsSelected is { } isSelected)
        {
            accesskit_node_set_selected(result, isSelected);
        }

        if (node.IsExpanded is { } isExpanded)
        {
            accesskit_node_set_expanded(result, isExpanded);
        }

        if (node.Popup is { } popup)
        {
            accesskit_node_set_has_popup(result, popup);
        }

        if (node.Orientation is { } orientation)
        {
            accesskit_node_set_orientation(result, orientation);
        }

        if (node.Live is { } live)
        {
            accesskit_node_set_live(result, live);
        }

        if (node.IsDisabled)
        {
            accesskit_node_set_disabled(result);
        }

        if (node.IsInvalid)
        {
            accesskit_node_set_invalid(result, accesskit_invalid.ACCESSKIT_INVALID_TRUE);
        }

        if (node.IsRequired)
        {
            accesskit_node_set_required(result);
        }

        if (node.IsReadOnly)
        {
            accesskit_node_set_read_only(result);
        }

        if (node.IsBusy)
        {
            accesskit_node_set_busy(result);
        }

        if (node.IsModal)
        {
            accesskit_node_set_modal(result);
        }

        if (node.ClipsChildren)
        {
            accesskit_node_set_clips_children(result);
        }
    }

    private static void WriteSet(accesskit_node result, AccessNode node)
    {
        if (node.Range is { } range)
        {
            accesskit_node_set_numeric_value(result, range.Value);
            accesskit_node_set_min_numeric_value(result, range.Minimum);
            accesskit_node_set_max_numeric_value(result, range.Maximum);
            if (range.Step > 0)
            {
                accesskit_node_set_numeric_value_step(result, range.Step);
            }
        }

        if (node.ActiveDescendant is { } active)
        {
            accesskit_node_set_active_descendant(result, active);
        }

        if (node.PositionInSet is { } position)
        {
            accesskit_node_set_position_in_set(result, (nuint)position);
        }

        if (node.SizeOfSet is { } size)
        {
            accesskit_node_set_size_of_set(result, (nuint)size);
        }

        if (node.Level is { } level)
        {
            accesskit_node_set_level(result, (nuint)level);
        }

        if (node.RowIndex is { } row)
        {
            accesskit_node_set_row_index(result, (nuint)row);
        }

        if (node.RowCount is { } rows)
        {
            accesskit_node_set_row_count(result, (nuint)rows);
        }

        if (node.ColumnIndex is { } column)
        {
            accesskit_node_set_column_index(result, (nuint)column);
        }

        if (node.ColumnCount is { } columns)
        {
            accesskit_node_set_column_count(result, (nuint)columns);
        }
    }
}
