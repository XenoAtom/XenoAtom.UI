// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using Gallery.Shell;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The code of the page for the author of a control, <c>doc/new-control.md</c>. It compiles, and does what the page says.</summary>
[TestClass]
public sealed partial class NewControlPageTests
{
    [TestMethod]
    public void Lever_KeepsTheContract() => ControlContract.Verify(
        static probe => new Lever { Name = "Pump" }.OnToggled(probe.Acted),
        new ContractOptions { Change = static lever => ((Lever)lever).IsOn = !((Lever)lever).IsOn });

    [TestMethod]
    public void Lever_LooksLikeTimbre() => StateSheet.Capture(static () => new Lever(), new StateSheetOptions { States = [ControlState.Normal, s_on, .. s_more] }).Verify();

    private static readonly ControlState s_on = new("On", static (app, lever) => lever.Toggle());

    private static readonly ControlState[] s_more = [ControlState.Hovered, ControlState.Pressed, ControlState.Focused, ControlState.Disabled];

    [TestMethod]
    public void Lever_HasItsPageInTheGallery()
    {
        var page = s_pages[0];
        ControlContract.Verify(() => page.Stage!().Control);
        var stage = page.Stage!();
        using var app = new TestApplication(() => new Window("Gallery") { Content = new HStack([stage.Control, .. stage.Knobs.Select(static knob => knob.Editor)]) });
        app.Find(Role.Switch, "IsOn").Click();
        Assert.IsTrue(((Lever)stage.Control).IsOn);
    }

    private static readonly GalleryPage[] s_pages =
    [
        new("Lever", Group, Icons.Power, "Turns something on or off, and shows it from far away.")
        {
            Stage = static () =>
            {
                var lever = new Lever { Name = "Pump" };
                return new Stage(lever, Knob.Switch("IsOn", lever.Bind.IsOn), Knob.Switch("IsEnabled", lever.Bind.IsEnabled));
            },
            Examples = [new("Off", "A lever without a body cannot be moved.", static () => new Lever { Name = "Locked", IsEnabled = false })],
            Sample = ("LeverSample.cs", LeverSample.Create),
            Keys = [("Space", "Moves the lever")],
            Doc = "doc/levers.md",
        },
    ];

    private const string Group = "Choose";

    private static class LeverSample
    {
        public static Visual Create() => new Lever { Name = "Sample" };
    }

    [TestMethod]
    public void Page_HasThisCode()
    {
        // Each sample but those of files of the library.
        var code = Squeeze(File.ReadAllText(GetPath()));
        var page = File.ReadAllText(Path.Combine(Path.GetDirectoryName(GetPath())!, "..", "..", "doc", "new-control.md"));
        var samples = page.Split("```csharp").Skip(1).Select(static part => part[..part.IndexOf("```", StringComparison.Ordinal)]).Where(static sample => !sample.TrimStart().StartsWith("// In ", StringComparison.Ordinal)).ToArray();
        Assert.IsGreaterThan(2, samples.Length);
        foreach (var sample in samples)
        {
            Assert.Contains(Squeeze(sample), code, StringComparison.Ordinal, sample);
        }

        static string Squeeze(string text) => string.Concat(text.Where(static character => !char.IsWhiteSpace(character)));

        static string GetPath([CallerFilePath] string path = "") => path;
    }
}

/// <summary>Turns something on and off.</summary>
public sealed partial class Lever : Pressable
{
    /// <summary>Called when a person or a program has moved the lever.</summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Toggled;

    /// <summary>Gets or sets whether it is on.</summary>
    [Bindable]
    public partial bool IsOn { get; set; }

    // With Theme.AnimatesControls, what does not glide fades to its new color.
    protected override int FadingStates => base.FadingStates | (IsOn ? 4 : 0);

    protected override ControlRenderer GetRenderer(Skin skin) => skin.GetLever(this);

    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.Switch;
        semantics.Actions |= SemanticActions.Toggle;
        semantics.Toggle = IsOn ? SemanticToggle.On : SemanticToggle.Off;
    }

    // After hot reload, a person finds what they have changed.
    protected internal override void OnReloaded(Visual old) => IsOn = ((Lever)old).IsOn;

    protected override void OnPress()
    {
        IsOn = !IsOn;
        Raise(ToggledEvent);
    }
}

/// <summary>Draws a lever as a cap in a well.</summary>
public class TimbreLever : ControlRenderer<Lever>
{
    private const int Cap = 1;

    public static TimbreLever Default { get; } = new();

    public override SizeHints Measure(Lever control, MeasureContext context)
    {
        var height = context.Sizes.SmallIcon + 4;
        return new SizeHints(context.RoundUp(new SizeF64((2 * height) - 4, height)));
    }

    public override void Render(Lever control, DrawContext context)
    {
        DrawFace(control, context);
        var way = control.IsOn ? context.Bounds.Width - context.Bounds.Height : 0;
        using (context.Moving(Cap, new PointF64(control.IsRightToLeft ? -way : way, 0), Motion.Sixteenth))
        {
            DrawCap(control, context);
        }
    }

    protected virtual void DrawFace(Lever control, DrawContext context)
    {
        var (bounds, radius) = (context.Bounds, context.Theme.Sizes.ChoiceRadius);
        if (!control.IsEffectivelyEnabled)
        {
            context.Outline(bounds, radius, 1, ThemeColor.Line);
        }
        else if (control.IsOn)
        {
            context.Fill(bounds, radius, ThemeColor.Accent);
        }
        else
        {
            context.Surface(bounds, radius, ThemeColor.Well, Relief.Well);
        }
    }

    protected virtual void DrawCap(Lever control, DrawContext context)
    {
        var (bounds, size, radius) = (context.Bounds, context.Bounds.Height - 4, context.Theme.Sizes.CapRadius);
        var place = RectF64.FromSize(control.IsRightToLeft ? bounds.Right - 2 - size : 2, 2, size, size);
        if (!control.IsEffectivelyEnabled || control.IsOn)
        {
            context.Fill(place, radius, control.IsEffectivelyEnabled ? ThemeColor.OnAccent : ThemeColor.InkOff);
        }
        else
        {
            context.Surface(place, radius, ThemeColor.Cap, Relief.Cap);
        }
    }
}

/// <summary>Draws a lever as a line with a square on it.</summary>
public class DraftLever : ControlRenderer<Lever>
{
    public static DraftLever Default { get; } = new();

    public override SizeHints Measure(Lever control, MeasureContext context) => TimbreLever.Default.Measure(control, context);

    public override void Render(Lever control, DrawContext context)
    {
        var (bounds, color) = (context.Bounds, !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsOn ? ThemeColor.AccentInk : ThemeColor.Ink);
        context.Fill(new RectF64(bounds.Left, bounds.Center.Y - .5, bounds.Right, bounds.Center.Y + .5), color);
        var isAtEnd = control.IsOn != control.IsRightToLeft;
        context.Fill(RectF64.FromSize(isAtEnd ? bounds.Right - bounds.Height : bounds.Left, 0, bounds.Height, bounds.Height), control.IsHovered ? ThemeColor.Accent : color);
    }
}

/// <summary>What the library has in <see cref="Skin"/> and <see cref="DraftSkin"/>.</summary>
internal static class LeverSkin
{
    public static ControlRenderer<Lever> GetLever(this Skin skin, Lever lever) => skin is DraftSkin ? DraftLever.Default : TimbreLever.Default;
}
