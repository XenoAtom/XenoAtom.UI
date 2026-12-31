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

    /// <summary>
    /// Gets whether nothing is missing in a field and nothing is wrong, also when this is not shown yet. A command can depend on it. A function that reads it runs again when it changes.
    /// </summary>
    /// <remarks>
    /// What is hidden, disabled or read-only in the form does not count, and neither does what is not in it now, such as a field in a closed <see cref="Collapsible"/> or in another tab.
    /// A form that is hidden or disabled itself still says what is missing in it.
    /// <code>
    /// var save = new Command("Save", Save) { CanExecute = () => form.IsComplete };
    /// </code>
    /// </remarks>
    public bool IsComplete => FindProblem(this, showsAll: false) is null;

    /// <summary>Shows what is missing and what is wrong in all fields, and gives the keyboard to the first one of them. It does nothing when the form is complete.</summary>
    /// <returns><see cref="IsComplete"/>.</returns>
    /// <remarks>
    /// This is for a button that is always on and says why it cannot do its work yet. In a dialog it is the <see cref="DialogButton.Check"/> of the button.
    /// <code>
    /// new Button("Save").Click(() => { if (form.Check()) Save(); });
    /// </code>
    /// </remarks>
    /// <exception cref="InvalidOperationException">This is not the UI thread.</exception>
    public bool Check()
    {
        VerifyAccess();
        using var untracked = Run.Untracked();
        if (SystemWindow?.FocusedVisual is TextField writing && IsSelfOrAround(writing))
        {
            // A shortcut does not take the keyboard from it, so nobody has said that the text is whole.
            writing.CommitEdit();
        }

        if (FindProblem(this, showsAll: true) is not { } first)
        {
            return true;
        }

        first.FocusFirst();
        return false;
    }

    /// <summary>Makes the form a new one: an empty field with <see cref="Field.IsRequired"/> is quiet until somebody has left it. The values stay as they are.</summary>
    /// <remarks>
    /// Only a form that somebody empties while it shows errors needs this, such as with a button "Clear". A field that the app empties is a new one anyway, and so is each field of a dialog that
    /// opens again. A value that is wrong still shows its error.
    /// </remarks>
    /// <exception cref="InvalidOperationException">This is not the UI thread.</exception>
    public void BeginNew()
    {
        VerifyAccess();
        BeginNew(this);

        static void BeginNew(Visual around)
        {
            foreach (var child in around.UntrackedChildren)
            {
                (child as Field)?.BeginNew();
                BeginNew(child);
            }
        }
    }

    /// <summary>Finds the first field, or control without a field, with a problem that somebody can solve.</summary>
    /// <param name="around">Where to look.</param>
    /// <param name="showsAll">Whether all fields with one show it from now on.</param>
    private static Visual? FindProblem(Visual around, bool showsAll)
    {
        // Not from a list of the fields: a form is also asked before it is in a window, and after its dialog has closed.
        Visual? first = null;
        foreach (var child in around.Children)
        {
            if (!child.IsVisible || !child.IsEnabled)
            {
                continue;
            }

            if (child is Field field && field.CanSolve)
            {
                first ??= field.Problem is not null ? field : null;
                if (showsAll)
                {
                    // Also one that is right: from now on it is no new one.
                    field.ShowProblem();
                }
            }

            if (child is IHasError known)
            {
                // Its parts are no controls of the form. One that has no field for itself says too what is wrong.
                first ??= known.Problem is not null ? child : null;
            }
            else if (first is null || showsAll)
            {
                var found = FindProblem(child, showsAll);
                first ??= found;
            }

            if (first is not null && !showsAll)
            {
                return first;
            }
        }

        return first;
    }

    /// <summary>Gets the width of all labels. A wider one in the content of a field comes after the field has read it, and then the field is measured again.</summary>
    [Bindable(Kind = PropertyKind.Content, IsCorrected = true)]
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
