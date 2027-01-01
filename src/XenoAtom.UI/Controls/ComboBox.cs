// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>A field for any text, with a list of some that are often meant. While somebody writes, the list has what fits. For a value that has to be in the list there is the <see cref="ComboBox{T}"/>.</summary>
/// <example>
/// <code>
/// var host = new State&lt;string&gt;("");
/// new ComboBox(host, "studio.local", "stage.local") { Name = "Host" };
/// </code>
/// </example>
/// <remarks>
/// Down or the arrow opens the list with all choices, and the first letter opens it with those that fit. The keyboard stays in the field. The arrows go to a row, Enter or a press takes it, and
/// Escape closes the list. Without a row, Enter means the text as it is.
/// </remarks>
public sealed partial class ComboBox : TextBox, IComboField
{
    private readonly ComboPart _part;
    private readonly Computed<int> _chosen;

    /// <summary>Initializes a new instance of the <see cref="ComboBox"/> class.</summary>
    /// <param name="text">The text, such as a <see cref="State{T}"/>. The user writes it.</param>
    /// <param name="choices">The texts in the list. <see cref="Choices"/> can have others later, or a list that changes.</param>
    public ComboBox(Source<string> text, params ReadOnlySpan<string> choices)
    {
        AddChild((_part = new ComboPart(this, this)).Button);
        _chosen = new Computed<int>(() =>
        {
            var chosen = Text;
            for (var i = 0; i < ChoiceCount; i++)
            {
                if (GetChoiceText(i) == chosen)
                {
                    return i;
                }
            }

            return -1;
        });
        Choices = choices.ToArray();
        this.Text(text);
    }

    /// <summary>Called when somebody has taken a text from the list, after <see cref="TextBox.Text"/> has it. <see cref="TextField.Committed"/> tells of each text that is finished.</summary>
    [RoutedEvent]
    public partial event EventHandler<ChosenEventArgs<string>>? Chosen;

    /// <summary>Gets or sets the texts in the list. The control follows a <see cref="BindableList{T}"/>, also while the list is open.</summary>
    [Bindable]
    public partial IReadOnlyList<string>? Choices { get; set; }

    /// <summary>Gets whether the list is open.</summary>
    [Bindable]
    public partial bool IsOpen { get; private set; }

    /// <summary>Gets the index of the choice with the text of the field, or -1.</summary>
    public int ChosenIndex => _chosen.Value;

    /// <summary>Gets how many choices there are.</summary>
    public int ChoiceCount => Choices?.Count ?? 0;

    /// <inheritdoc/>
    private protected override Visual? EndPart => _part?.Button;

    bool IComboField.IsOpen
    {
        get => IsOpen;
        set => IsOpen = value;
    }

    bool IComboField.TakesOnlyChoices => false;

    string IComboField.ValueText => Text ?? "";

    /// <summary>Opens the list with all choices. It does nothing when it is open, without choices, or while nobody can write.</summary>
    /// <exception cref="InvalidOperationException">The control is not in a window, or this is not the UI thread.</exception>
    public void Open()
    {
        if (!IsOpen)
        {
            _part.Open();
        }
    }

    /// <summary>Closes the list. The text stays as it is.</summary>
    /// <exception cref="InvalidOperationException">This is not the UI thread.</exception>
    public void Close() => _part.Close();

    /// <summary>Gets the text of a choice.</summary>
    /// <param name="index">The index of the choice.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentOutOfRangeException">There is no such choice.</exception>
    public string GetChoiceText(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, ChoiceCount);
        return Choices![index] ?? "";
    }

    void IComboField.Choose(int index)
    {
        var text = GetChoiceText(index);
        BeginEdit();
        CancelComposition();
        ReplaceText(text);
        TellText(isChosen: true);
        if (HasListener(ChosenEvent))
        {
            Raise(ChosenEvent, new ChosenEventArgs<string>(text));
        }

        Commit(isEnter: true);
        Raise(CellEditing.FinishedEvent);
    }

    void IComboField.GoBack()
    {
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        _part.Describe(ref semantics);
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (_part.TryAct(request, out var isDone))
        {
            return isDone;
        }

        _part.BeQuiet(true);
        try
        {
            return base.OnAction(request);
        }
        finally
        {
            _part.BeQuiet(false);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (!_part.OnKey(ref e))
        {
            base.OnKeyDown(ref e);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnFocusLost()
    {
        _part.Close();
        base.OnFocusLost();
    }

    /// <inheritdoc/>
    private protected override void TellText() => TellText(isChosen: false);

    private void TellText(bool isChosen)
    {
        base.TellText();
        if (!isChosen)
        {
            _part.OnText();
        }
    }
}
