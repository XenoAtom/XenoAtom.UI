// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI;

public partial class Window
{
    // After a hint the next ones come at once for a beat: the user reads what the buttons do.
    private static readonly TimeSpan s_nextTooltip = TimeSpan.FromMilliseconds(500);

    // The visual under the mouse whose hint is open, waits, or was closed by something that the user has done.
    private Visual? _tooltipOwner;
    private TimeSpan? _tooltipLeftAt;

    // The visual of the hint was scrolled since the last frame.
    private bool _hasScrolledTooltip;

    /// <summary>Finds the hint for what is under the mouse.</summary>
    private void UpdateTooltip(in InputEvent input)
    {
        if (input.HeldButtons != PointerButtons.None)
        {
            // After the release the hint of the same visual does not come again.
            return;
        }

        Visual? owner = null;
        if (input.PointerKind == PointerKind.Mouse && _watches is null && Application is not null)
        {
            // A hint could cover a question that a person has to read, and it would be something new to read.
            owner = _hovered;
            while (owner is not null && owner.Input?.Tooltip is null)
            {
                owner = owner.PlaceParent;
            }
        }

        if (ReferenceEquals(owner, _tooltipOwner))
        {
            return;
        }

        HideTooltip();
        if (owner is null && IsPointerResting)
        {
            // Something lies over the visual now, such as a popup. When it goes, the pointer has not come back.
            return;
        }

        (_tooltipOwner, _hasScrolledTooltip) = (owner, false);
        owner?.Input!.Tooltip!.Enter(owner, isAtOnce: _tooltipLeftAt is { } left && Now - left < s_nextTooltip);
    }

    /// <summary>The user does something. The hint comes again when the pointer comes back to its visual.</summary>
    private void HideTooltip()
    {
        if (_tooltipOwner?.Input?.Tooltip is { } tooltip)
        {
            var wasOpen = tooltip.Leave();
            _tooltipLeftAt = wasOpen && Application is not null ? Now : _tooltipLeftAt;
        }
    }

    private bool IsTooltipIn(Visual visual)
    {
        var owner = _tooltipOwner;
        while (owner is not null && !ReferenceEquals(owner, visual))
        {
            owner = owner.PlaceParent;
        }

        return owner is not null;
    }

    private void ForgetTooltip(Visual visual)
    {
        if (ReferenceEquals(visual, _tooltipOwner))
        {
            HideTooltip();
            _tooltipOwner = null;
        }
    }
}
