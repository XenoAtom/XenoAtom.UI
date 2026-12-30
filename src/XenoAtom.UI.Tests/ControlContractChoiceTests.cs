// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The contract finds the faults of a control in which one of several is chosen.</summary>
[TestClass]
public sealed partial class ControlContractChoiceTests
{
    public enum Fault
    {
        None,
        IgnoresArrows,
        IgnoresTools,
        IgnoresClicks,
        ActsTwice,
        ActsWhenDisabled,
        SaysThatAToolIsAPerson,
        ForgetsAtReload,
        HasNoName,
    }

    [TestMethod]
    [DataRow(Fault.IgnoresArrows, "Actions: After an arrow it has not chosen another one")]
    [DataRow(Fault.IgnoresTools, "Actions: After Select of a screen reader it has not chosen another one")]
    [DataRow(Fault.IgnoresClicks, "Actions: After a click it has not chosen another one")]
    [DataRow(Fault.ActsTwice, "Actions: After Select of a screen reader it has acted 2 times, and not once")]
    [DataRow(Fault.ActsWhenDisabled, "Disabled: Something else is chosen although it is disabled")]
    [DataRow(Fault.SaysThatAToolIsAPerson, "WhoActs: After the action of a program its event says that a person has acted")]
    [DataRow(Fault.ForgetsAtReload, "Reload: Hot reload loses what a person has changed")]
    [DataRow(Fault.HasNoName, "can be chosen and has no name")]
    public void EachFault_IsFound(Fault fault, string message)
        => Assert.Contains(message, Assert.ThrowsExactly<TestFailedException>(() => Verify(fault)).Message);

    [TestMethod]
    public void AControlThatIsRight_Passes() => Verify(Fault.None);

    private static void Verify(Fault fault)
        => ControlContract.Verify(probe => new Chooser(fault, probe), new ContractOptions { Application = new TestOptions { RecordFolder = null } });

    private sealed partial class Chooser : Panel
    {
        private readonly Fault _fault;

        public Chooser(Fault fault, ActionProbe probe) : base(new Choice(fault == Fault.HasNoName ? "" : "One"), new Choice("Two"), new Choice("Three"))
        {
            _fault = fault;
            RoutedEventArgs? byAPerson = null;
            Picked += (_, e) =>
            {
                byAPerson = e.IsFromProgram ? byAPerson : e;
                probe.Acted(fault == Fault.SaysThatAToolIsAPerson ? byAPerson ?? e : e);
            };
        }

        [RoutedEvent]
        public partial event EventHandler<RoutedEventArgs>? Picked;

        [Bindable]
        public partial int Chosen { get; set; }

        protected internal override bool IsFocusable => true;

        protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.List;

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            foreach (var child in Children)
            {
                context.Measure(child, context.Constraints);
            }

            return new SizeHints(new SizeF64(60, 60));
        }

        protected override void OnArrange(ArrangeContext context)
        {
            for (var i = 0; i < Children.Length; i++)
            {
                context.Arrange(Children[i], RectF64.FromSize(0, i * 20, 60, 20));
            }
        }

        protected override void OnRender(DrawContext context)
        {
            context.Outline(context.Bounds, 0, 1, !IsEffectivelyEnabled ? ThemeColor.Line : IsFocused && Window!.IsFocusVisible ? ThemeColor.Accent : ThemeColor.Ink);
            foreach (var child in Children)
            {
                context.Draw(child);
            }
        }

        protected internal override void OnKeyDown(ref KeyEvent e)
        {
            if (e.Key == Key.Down && e.Modifiers == KeyModifiers.None && _fault != Fault.IgnoresArrows)
            {
                e.IsHandled = true;
                Choose((Chosen + 1) % 3);
            }
        }

        protected override void OnAttached()
        {
            if (_fault == Fault.ActsWhenDisabled)
            {
                // The framework sends no key to it then. A handler around it does not know that it is disabled.
                Parent!.OnPreviewKeyDown((_, ref e) => Chosen = e.Key == Key.Down && !IsEnabled ? Chosen + 1 : Chosen);
            }
        }

        protected internal override void OnReloaded(Visual old) => Chosen = _fault == Fault.ForgetsAtReload ? 0 : ((Chooser)old).Chosen;

        public void Click(Choice choice)
        {
            if (_fault != Fault.IgnoresClicks)
            {
                Choose(Children.IndexOf(choice));
            }
        }

        public bool Select(Choice choice)
        {
            if (_fault != Fault.IgnoresTools)
            {
                Choose(Children.IndexOf(choice));
            }

            return true;
        }

        private void Choose(int index)
        {
            var isOther = Chosen != index;
            Chosen = index;
            for (var i = isOther ? _fault == Fault.ActsTwice ? 2 : 1 : 0; i > 0; i--)
            {
                Raise(PickedEvent);
            }
        }
    }

    private sealed class Choice(string text) : Visual
    {
        protected internal override bool IsPointerTarget => true;

        private Chooser Around => (Chooser)Parent!;

        protected internal override void Describe(ref Semantics semantics)
        {
            (semantics.Role, semantics.Name, semantics.Actions) = (Role.ListItem, text, SemanticActions.Select);
            if (Around.Children.IndexOf(this) == Around.Chosen)
            {
                semantics.States |= SemanticStates.Selected;
            }
        }

        protected internal override bool OnAction(in SemanticRequest request) => request.Action == SemanticActions.Select ? Around.Select(this) : base.OnAction(request);

        protected internal override void OnPointerReleased(ref PointerEvent e) => Around.Click(this);

        protected internal override void OnPointerPressed(ref PointerEvent e) => e.IsHandled = true;

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(60, 20));

        protected override void OnRender(DrawContext context) => context.Fill(context.Bounds.Deflate(4), 0, Around.Children.IndexOf(this) == Around.Chosen ? ThemeColor.Accent : ThemeColor.Well);
    }
}
