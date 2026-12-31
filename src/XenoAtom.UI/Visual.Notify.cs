// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;

namespace XenoAtom.UI;

public partial class Visual : IRunNotifier
{
    /// <summary>Gets the picture in which the place of this visual counts: for one that starts a group this is the group around it.</summary>
    private RecordRun? GroupAround => StartsGroup ? PlaceParent?.Group : Group;

    /// <summary>
    /// Gets whether a change of the visuals in this one changes what is there for the panel around: this is a structure, or the panel in which one has its
    /// visuals.
    /// </summary>
    private bool DecidesOnStructure => HasContentOnly || PlaceParent is { HasContentOnly: true };

    /// <inheritdoc/>
    bool IRunNotifier.Notifies(Run run, int kind) => run switch
    {
        MeasureRun measure => NotifiesLayout(measure.Visual, kind, isMeasure: true),
        ArrangeRun arrange => NotifiesLayout(arrange.Visual, kind, isMeasure: false),
        RecordRun group => kind switch
        {
            PropertyKind.Visibility => ReferenceEquals(Group, group) || ReferenceEquals(GroupAround, group),
            PropertyKind.Picture or PropertyKind.Bounds or PropertyKind.Children => ReferenceEquals(Group, group),
            PropertyKind.Position => ReferenceEquals(GroupAround, group),
            PropertyKind.Scale => ReferenceEquals(group.Root.SystemWindow, this),
            _ => false,
        },
        _ => false,
    };

    /// <inheritdoc/>
    void IRunNotifier.NotifyRuns(Binding property, int kind)
    {
        if (SystemWindow is null)
        {
            // There are no runs. When it comes into a window, all of them are new.
            return;
        }

        switch (kind)
        {
            case PropertyKind.Size:
                InvalidateMeasures(property);
                NotifyPanels(property, isMeasured: true);
                break;
            case PropertyKind.Share:
                NotifyPanels(property, isMeasured: true);
                break;
            case PropertyKind.Place:
                NotifyPanels(property, isMeasured: false);
                if (PlaceParent is null)
                {
                    _arrange?.Invalidate(property);
                }

                break;
            case PropertyKind.Visibility:
                InvalidateMeasures(property);
                _arrange?.Invalidate(property);
                NotifyPanels(property, isMeasured: true);
                Group?.Invalidate(property);
                GroupAround?.Invalidate(property);
                break;
            case PropertyKind.Picture:
                Group?.Invalidate(property);
                break;
            case PropertyKind.Position:
                GroupAround?.Invalidate(property);
                break;
            case PropertyKind.Bounds:
                _arrange?.Invalidate(property);
                Group?.Invalidate(property);
                break;
            case PropertyKind.Children:
                InvalidateMeasures(property);
                _arrange?.Invalidate(property);
                Group?.Invalidate(property);
                if (DecidesOnStructure)
                {
                    NotifyPanels(property, isMeasured: true);
                }

                break;
            case PropertyKind.Content:
                InvalidateMeasures(property);
                _arrange?.Invalidate(property);
                break;
            case PropertyKind.Scale:
                NotifyAll(property);
                break;
        }
    }

    /// <summary>Gets whether an answer or the arrange run of a visual, which can be this one, hears of the changes of this one.</summary>
    private bool NotifiesLayout(Visual reader, int kind, bool isMeasure)
    {
        var isOwn = ReferenceEquals(reader, this);
        return kind switch
        {
            PropertyKind.Size => (isOwn && isMeasure) || reader.IsPanelOf(this),
            PropertyKind.Share => reader.IsPanelOf(this),
            PropertyKind.Place => !isMeasure && ((isOwn && PlaceParent is null) || reader.IsPanelOf(this)),
            PropertyKind.Visibility => isOwn || reader.IsPanelOf(this),
            PropertyKind.Bounds => isOwn && !isMeasure,
            PropertyKind.Children => isOwn || (DecidesOnStructure && reader.IsPanelOf(this)),
            PropertyKind.Content => isOwn,
            PropertyKind.Scale => ReferenceEquals(reader.SystemWindow, this),
            _ => false,
        };
    }

    /// <summary>Gets whether this visual gives another one its place, also when there are structures between them.</summary>
    private bool IsPanelOf(Visual visual)
    {
        for (var panel = visual.PlaceParent; panel is not null; panel = panel.PlaceParent)
        {
            if (ReferenceEquals(panel, this))
            {
                return true;
            }

            if (!panel.HasContentOnly)
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>Notifies all for whom <see cref="IsPanelOf"/> is true.</summary>
    private void NotifyPanels(Binding property, bool isMeasured)
    {
        for (var panel = PlaceParent; panel is not null; panel = panel.PlaceParent)
        {
            if (isMeasured)
            {
                panel.InvalidateMeasures(property);
            }

            panel._arrange?.Invalidate(property);
            if (!panel.HasContentOnly)
            {
                return;
            }
        }
    }

    private void NotifyAll(Binding property)
    {
        InvalidateMeasures(property);
        _arrange?.Invalidate(property);
        if (StartsGroup)
        {
            Group!.Invalidate(property);
        }

        foreach (var child in UntrackedChildren)
        {
            child.NotifyAll(property);
        }

        // A layer lies above the window, and is not one of its children.
        if (this is Window window)
        {
            foreach (var layer in window.Layers)
            {
                layer.NotifyAll(property);
            }
        }
    }

    private void InvalidateMeasures(Binding property)
    {
        foreach (var measure in _measures)
        {
            measure.Invalidate(property);
        }
    }
}
