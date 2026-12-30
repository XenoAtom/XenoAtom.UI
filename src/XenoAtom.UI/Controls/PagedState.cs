// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;

namespace XenoAtom.UI.Controls;

/// <summary>What stands in a list without items whose items come from somewhere: that it waits, that it has failed, or that there are none.</summary>
internal sealed class PagedState<T> : Structure
{
    public PagedState(PagedItems<T> items, Func<Func<Visual>?> getEmpty) => SetContent(new VStack(
        new If(() => items.Error is not null, () => new VStack(
            new TextBlock { Color = ThemeColor.InkSoft }.Text(() => items.Error?.Message),
            new Button(new TextBlock().Text(() => UIStrings.Of(this).TryAgain)).Click(items.Retry)) { Spacing = 8 }),
        new If(() => items.Error is null && items.Count is null, static () => new Spinner()),
        new If(() => items.Error is null && items.Count is not null && getEmpty() is not null, () => getEmpty()!())));

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics) => semantics.Role = Role.Group;

    internal override void UpdateContent()
    {
    }
}
