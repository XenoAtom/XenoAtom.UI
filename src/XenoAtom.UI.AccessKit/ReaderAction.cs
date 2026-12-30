// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Accessibility;
using static XenoAtom.Interop.accesskit;

namespace XenoAtom.UI.AccessKit;

/// <summary>What a screen reader asks for, as a value.</summary>
/// <param name="Target">The node.</param>
/// <param name="Actions">What counts as an answer. It is none for a selection, and for what the framework does not know.</param>
/// <param name="Value">The value, or <see langword="null"/>.</param>
/// <param name="Number">The value of what has a number, or <see langword="null"/>.</param>
/// <param name="Selection">The part of a text that the reader selects, or <see langword="null"/>.</param>
internal readonly record struct ReaderAction(ulong Target, SemanticActions Actions, string? Value = null, double? Number = null, accesskit_text_selection? Selection = null)
{
    public static unsafe ReaderAction Create(in accesskit_action_request request)
    {
        var target = request.target_node;
        ref readonly var data = ref request.data.value.accesskit_action_data__field_1;
        var tag = request.data.has_value ? request.data.value.tag : (accesskit_action_data_Tag)uint.MaxValue;
        return request.action switch
        {
            // It is the one action that a reader has for all that a person clicks, also for a field.
            accesskit_action.ACCESSKIT_ACTION_CLICK => new ReaderAction(
                target,
                SemanticActions.Press | SemanticActions.Toggle | SemanticActions.Select | SemanticActions.Expand | SemanticActions.Collapse | SemanticActions.Focus),
            accesskit_action.ACCESSKIT_ACTION_FOCUS => new ReaderAction(target, SemanticActions.Focus),
            accesskit_action.ACCESSKIT_ACTION_EXPAND => new ReaderAction(target, SemanticActions.Expand),
            accesskit_action.ACCESSKIT_ACTION_COLLAPSE => new ReaderAction(target, SemanticActions.Collapse),
            accesskit_action.ACCESSKIT_ACTION_INCREMENT => new ReaderAction(target, SemanticActions.Increase),
            accesskit_action.ACCESSKIT_ACTION_DECREMENT => new ReaderAction(target, SemanticActions.Decrease),
            accesskit_action.ACCESSKIT_ACTION_SCROLL_INTO_VIEW => new ReaderAction(target, SemanticActions.ScrollIntoView),
            accesskit_action.ACCESSKIT_ACTION_SHOW_CONTEXT_MENU => new ReaderAction(target, SemanticActions.ShowMenu),
            accesskit_action.ACCESSKIT_ACTION_SET_VALUE when tag == accesskit_action_data_Tag.ACCESSKIT_ACTION_DATA_VALUE => new ReaderAction(
                target, SemanticActions.SetValue, Marshal.PtrToStringUTF8((nint)data.accesskit_action_data__union_0__field_1.value) ?? ""),
            accesskit_action.ACCESSKIT_ACTION_SET_VALUE when tag == accesskit_action_data_Tag.ACCESSKIT_ACTION_DATA_NUMERIC_VALUE => new ReaderAction(
                target, SemanticActions.SetValue, Number: data.accesskit_action_data__union_0__field_2.numeric_value),
            accesskit_action.ACCESSKIT_ACTION_SET_TEXT_SELECTION when tag == accesskit_action_data_Tag.ACCESSKIT_ACTION_DATA_SET_TEXT_SELECTION => new ReaderAction(
                target, SemanticActions.None, Selection: data.accesskit_action_data__union_0__field_7.set_text_selection),
            _ => new ReaderAction(target, SemanticActions.None),
        };
    }
}
