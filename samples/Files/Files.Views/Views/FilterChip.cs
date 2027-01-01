// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Files.Views;

/// <summary>A choice that leaves only some of the files: a type, a date or a size. It says how many files it leaves.</summary>
internal sealed class FilterChip : Pressable
{
    private readonly Func<bool> _isOn;
    private readonly Action _press;
    private readonly Func<int> _count;
    private readonly string _text;

    /// <summary>Initializes a new instance of the <see cref="FilterChip"/> class.</summary>
    /// <param name="text">What it leaves.</param>
    /// <param name="type">The type of the files that it leaves, whose sign it shows, or <see langword="null"/>.</param>
    /// <param name="count">How many files it leaves.</param>
    /// <param name="isOn">Whether it is chosen.</param>
    /// <param name="press">Chooses it, or takes the choice back.</param>
    public FilterChip(string text, FileType? type, Func<int> count, Func<bool> isOn, Action press)
    {
        (_text, Type, _count, _isOn, _press) = (text, type, count, isOn, press);
        AddChild(Label = new HStack(
            new TextBlock(text) { MaxLines = 1, VerticalAlignment = VerticalAlignment.Center },
            new TextBlock(() => $"{count():N0}") { Kind = TextKind.Caption, MaxLines = 1, VerticalAlignment = VerticalAlignment.Center }.Color(() => isOn() ? ThemeColor.InkSoft : ThemeColor.InkFaint)) { Spacing = 6 });
    }

    /// <summary>Gets whether it is chosen.</summary>
    public bool IsOn => _isOn();

    /// <summary>Gets the type of the files that it leaves, or <see langword="null"/>.</summary>
    public FileType? Type { get; }

    /// <summary>Gets whether it is the one that leaves all files. Nobody has to choose it, so it is quiet while it is on.</summary>
    public bool LeavesAll { get; init; }

    /// <summary>Gets its text.</summary>
    public Visual Label { get; }

    /// <summary>Makes the chips for the files of a folder. One without files is not there, unless it is chosen.</summary>
    public static Visual CreateRow(FolderView view)
    {
        var row = new WrapStack { Spacing = 6, LineSpacing = 6, HorizontalAlignment = HorizontalAlignment.Stretch };
        row.Name = "Filters";
        row.Add(new FilterChip("All", null, () => view.Summary.Count, () => !view.Filter.HasChoice, () => view.Filter = view.Filter with { Type = null, IsRecent = false, IsLarge = false }) { LeavesAll = true });
        for (var i = 0; i < FileTypes.Count; i++)
        {
            var type = (FileType)i;
            row.Add(new FilterChip(FileTypes.GetName(type), type, () => view.Summary.GetCount(type), () => view.Filter.Type == type, () => view.Filter = view.Filter with { Type = view.Filter.Type == type ? null : type })
                .IsVisible(() => view.Summary.GetCount(type) > 0 || view.Filter.Type == type));
        }

        row.Add(new FilterChip("Last 7 days", null, () => view.Summary.RecentCount, () => view.Filter.IsRecent, () => view.Filter = view.Filter with { IsRecent = !view.Filter.IsRecent })
            .IsVisible(() => view.Summary.RecentCount > 0 || view.Filter.IsRecent));
        row.Add(new FilterChip("Above 1 MB", null, () => view.Summary.LargeCount, () => view.Filter.IsLarge, () => view.Filter = view.Filter with { IsLarge = !view.Filter.IsLarge })
            .IsVisible(() => view.Summary.LargeCount > 0 || view.Filter.IsLarge));
        return row;
    }

    /// <inheritdoc/>
    protected override bool TakesEnter => true;

    /// <inheritdoc/>
    protected override void OnPress() => _press();

    /// <inheritdoc/>
    /// <remarks>It stands in a row, where a pointer that moves would leave a trail.</remarks>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin) => ChipRenderer.Default;

    /// <inheritdoc/>
    protected override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        (semantics.Role, semantics.Name, semantics.Value) = (Role.ToggleButton, _text, FileTexts.GetCount(_count(), "item", "items"));
        semantics.Actions |= SemanticActions.Press | SemanticActions.Toggle;
        semantics.Toggle = IsOn ? SemanticToggle.On : SemanticToggle.Off;
    }

    private sealed class ChipRenderer : ControlRenderer<FilterChip>
    {
        private const double Side = 9;

        public static ChipRenderer Default { get; } = new();

        public override SizeHints Measure(FilterChip control, MeasureContext context)
        {
            var label = context.Measure(control.Label, LayoutConstraints.Unbounded, TextKind.Body).Natural;
            return new SizeHints(context.RoundUp(new SizeF64(label.Width + (2 * Side) + GetSignRoom(control, context.Sizes), Math.Max(24, label.Height + 6))));
        }

        public override void Arrange(FilterChip control, ArrangeContext context)
            => context.Arrange(control.Label, new RectF64(Side + GetSignRoom(control, context.Sizes), 0, Math.Max(0, context.Bounds.Width - Side), context.Bounds.Height), HorizontalAlignment.Start, VerticalAlignment.Center);

        public override void Render(FilterChip control, DrawContext context)
        {
            var (bounds, radius) = (context.Bounds, context.Theme.Sizes.ControlRadius);
            var isOn = control.IsOn;
            if (isOn || control.IsHovered)
            {
                context.Fill(bounds, radius, !isOn ? ThemeColor.Hover : control.LeavesAll ? ThemeColor.Key : ThemeColor.AccentSoft);
            }

            context.Outline(bounds, radius, 1, isOn && !control.LeavesAll ? ThemeColor.Accent : isOn || control.IsHovered || context.Theme.Mode == ThemeMode.HighContrast ? ThemeColor.LineStrong : ThemeColor.Line);
            if (control.Type is { } type)
            {
                var sign = context.Sizes.SmallIcon;
                context.Icon(FileHues.GetIcon(type), RectF64.FromSize(control.IsRightToLeft ? bounds.Width - Side - sign : Side, (bounds.Height - sign) / 2, sign, sign), type == FileType.Folder ? context.GetFolderColor() : FileHues.Get(type));
            }

            context.Draw(control.Label, isOn ? ThemeColor.Ink : ThemeColor.InkSoft);
            if (control.IsFocused && control.Window is { IsFocusVisible: true })
            {
                context.FocusRing(bounds, radius);
            }
        }

        private static double GetSignRoom(FilterChip control, ThemeSizes sizes) => control.Type is null ? 0 : sizes.SmallIcon + 5;
    }
}
