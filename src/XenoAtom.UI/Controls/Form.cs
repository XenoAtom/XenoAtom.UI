// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Layout;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Puts fields one below the other, and gives their labels one width: the one of the widest label.</summary>
/// <remarks>
/// This also counts for fields that are deeper in the form, such as in a <see cref="Group"/>, so the controls of all groups begin at one line.
/// <code>
/// new Form(
///     new Field("Name", new TextBox().Text(name)),
///     new Field("Port", TextBox.For&lt;int>().Value(port)))
/// </code>
/// </remarks>
public sealed partial class Form : Panel
{
    private readonly List<Field> _fields = [];

    /// <summary>Initializes a new instance of the <see cref="Form"/> class.</summary>
    /// <param name="children">The fields, and what else is in the form.</param>
    public Form(params ReadOnlySpan<Visual> children) : base(children) => HorizontalAlignment = HorizontalAlignment.Stretch;

    /// <summary>Gets or sets the distance between two visuals.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double Spacing { get; set; } = 8;

    /// <summary>Gets the width of all labels.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    private partial double LabelWidth { get; set; }

    /// <summary>Gets or sets how often a field has come. The form looks then which ones are hidden.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    private partial int FieldsVersion { get; set; }

    internal void AddField(Field field)
    {
        field.IsCounted = true;
        _fields.Add(field);
        FieldsVersion = Bind.FieldsVersion.Peek() + 1;
    }

    internal void RemoveField(Field field)
    {
        _fields.Remove(field);
        TakeWidth(field, 0);
    }

    /// <summary>Takes the width that the label of a field needs, and gets the one of all labels. While a form is measured for the first time, a wider label measures those before it again.</summary>
    internal double Share(Field field, double width)
    {
        TakeWidth(field, width);
        return LabelWidth;
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        CountFields();
        var padding = context.Round(Padding);
        return StackLayout.Measure(context.Deflate(padding), Children, Spacing, isVertical: true).Inflate(padding);
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
        => StackLayout.Arrange(context, Children, context.Bounds.Deflate(context.Round(Padding)), Spacing, isVertical: true);

    /// <summary>A field that is hidden, or in something that is, has no label that needs room.</summary>
    private void CountFields()
    {
        _ = FieldsVersion;
        foreach (var field in _fields)
        {
            field.IsCounted = IsShown(field);
        }

        var widest = GetWidest();
        if (widest != Bind.LabelWidth.Peek())
        {
            LabelWidth = widest;
        }
    }

    private bool IsShown(Field field)
    {
        for (Visual? visual = field; visual is not null && !ReferenceEquals(visual, this); visual = visual.Parent)
        {
            if (!visual.IsVisible)
            {
                return false;
            }
        }

        return true;
    }

    private double GetWidest()
    {
        var widest = 0.0;
        foreach (var field in _fields)
        {
            widest = field.IsCounted ? Math.Max(widest, field.LabelWidth) : widest;
        }

        return widest;
    }

    private void TakeWidth(Field field, double width)
    {
        var old = field.LabelWidth;
        if (old == width)
        {
            return;
        }

        field.LabelWidth = width;
        var widest = Bind.LabelWidth.Peek();
        if (width < widest && old == widest)
        {
            // It was the widest one.
            LabelWidth = GetWidest();
        }
        else if (width > widest)
        {
            LabelWidth = width;
        }
    }
}
