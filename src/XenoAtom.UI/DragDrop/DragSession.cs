// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.DragDrop;

/// <summary>What the user drags now: something of the application, or something from another one. There is one pointer, so there is one session, which is used again.</summary>
internal sealed class DragSession : DragController
{
    // How long the pointer stays over something closed until it opens.
    private static readonly TimeSpan s_openTime = TimeSpan.FromMilliseconds(700);

    private readonly Application _application;
    private readonly DropEvent _event = new();
    private readonly UITimer _opening;
    private readonly UITimer _scrolling;

    // The window that gets the events of the pointer, or null while nothing of the application is dragged.
    private Window? _source;
    private DragData? _data;
    private bool _isFromOutside;

    // Who drags, in the window of the source.
    private (PointerKind Kind, long Id, PointerButton Button) _pointer;
    private KeyModifiers _modifiers;

    // What a finger has pressed that has not moved since then, and where. When it goes up there, the user wants the menu.
    private (Visual Visual, PointF64 Position)? _rest;

    // The window over which the pointer is, the place in it, and the visual there.
    private Window? _window;
    private PointF64 _position;
    private Visual? _found;

    // Whether it is outside of all windows, for a drag that does something there.
    private bool _isOutside;

    // Who takes it, and what.
    private DropTarget? _target;
    private object? _content;
    private Layer? _layer;
    private DragOverlay? _overlay;
    private KeyDrop? _keys;

    // The target below the pointer that shows the drag by itself, or null.
    private IDropWatcher? _watcher;

    // Whether something has opened, so that there can be other targets as soon as the pointer is over something else.
    private bool _hasOpened;
    private bool _hasNewOffers;

    // Who has refused it with something that it knows, and why, while nobody takes it.
    private (Visual Visual, string? Reason)? _refusal;

    // Where the hand holds the row that is dragged, and where a visual that is dragged was in the window of the source.
    private PointF64? _grip;
    private Visual? _dragged;

    // The picture that goes to its place after the end, and who closes its layer then.
    private (Layer Layer, DragOverlay Overlay)? _landing;
    private UITimer? _landed;

    // Sends the picture there after the layout.
    private (Window Window, Run Run)? _flight;

    // What the system drags to another application now, and the window from which it went out.
    private (Window Window, DragData Data)? _out;

    // What the window thread gives to the system when the pointer leaves all windows.
    private DragOutRequest? _request;

    public DragSession(Application application)
    {
        _application = application;
        _opening = new UITimer(s_openTime, OpenFound);
        _scrolling = new UITimer(EdgeScroll.Interval, Scroll) { IsRepeating = true };
    }

    /// <summary>Gets what Cut, Copy and Paste do.</summary>
    public KeyDrop Keys => _keys ??= new KeyDrop(_application);

    public override bool TryStart(Window window, Visual pressed, in InputEvent input)
    {
        return FindSource(pressed) is var (create, visual) && create() is { } data && Start(window, pressed, data, input, visual);
    }

    /// <summary>Starts a drag of something that an app has not marked with <c>Drag</c>, such as a tab that leaves its row.</summary>
    /// <param name="window">The window with the pointer.</param>
    /// <param name="pressed">What the pointer has pressed.</param>
    /// <param name="data">What is dragged.</param>
    /// <param name="input">The last event of the pointer.</param>
    /// <param name="dragged">The visual that leaves its place, or <see langword="null"/>.</param>
    /// <returns>Whether it has started.</returns>
    public bool Start(Window window, Visual pressed, DragData data, in InputEvent input, Visual? dragged = null)
    {
        // The function of the app can have opened a dialog, or closed the window.
        if (window.Application is null || !window.CanUse(pressed))
        {
            data.Ended?.Invoke(DropEffect.None);
            return false;
        }

        End(DropEffect.None);
        EndOut(DropEffect.None);
        (_source, _data, _isFromOutside) = (window, data, false);
        _pointer = (input.PointerKind, input.PointerId, input.HeldButtons == PointerButtons.Right ? PointerButton.Right : PointerButton.Left);
        _rest = input.PointerKind == PointerKind.Touch ? (pressed, input.Position) : null;

        // The systems drag on only with the mouse.
        _request = input.PointerKind == PointerKind.Mouse && (_application.Features & PlatformFeatures.DragOut) != 0 && GetOutside(data) is { } content ? new ContentDragOut(content, input.Time) : null;
        window.View!.DragOutContent = _request;
        window.View.IsDragging = true;
        window.BeginDrag();
        try
        {
            Lift(data, dragged, input.Position);
            Move(input);
        }
        catch
        {
            End(DropEffect.None);
            throw;
        }

        return true;
    }

    public override bool Handle(Window window, in InputEvent input)
    {
        try
        {
            return Take(window, input);
        }
        catch
        {
            // Nobody knows what the drag would do now.
            End(DropEffect.None);
            throw;
        }
    }

    private bool Take(Window window, in InputEvent input)
    {
        if (!ReferenceEquals(window, _source))
        {
            // The pointer comes only to the window of the press. A key can come to another one.
            return _source is not null && input.Kind == InputEventKind.KeyDown && HandleKey(input);
        }

        if (input.Kind is InputEventKind.KeyDown or InputEventKind.KeyUp)
        {
            return HandleKey(input);
        }

        if ((input.PointerKind, input.PointerId) != (_pointer.Kind, _pointer.Id))
        {
            // A second finger does nothing.
            return input.IsPointer;
        }

        switch (input.Kind)
        {
            case InputEventKind.PointerMoved:
                if (_rest is { } rest && PointerPress.IsFar(rest.Position, input.Position, input.PointerKind))
                {
                    _rest = null;
                }

                Move(input);
                return true;
            case InputEventKind.PointerReleased when _rest is var (pressed, position):
                End(DropEffect.None);
                if (ReferenceEquals(pressed.SystemWindow, window) && window.CanUse(pressed))
                {
                    pressed.RequestContext(position);
                }

                return true;
            case InputEventKind.PointerReleased when input.Button == _pointer.Button:
                Move(input);
                Drop(wasKnown: true);
                return true;
            case InputEventKind.PointerPressed or InputEventKind.PointerCanceled:
                // Another button takes it back, as on each desktop.
                End(DropEffect.None);
                return true;
            default:
                // The wheel scrolls also while something is dragged.
                return input.Kind != InputEventKind.PointerScrolled;
        }
    }

    public override void HandleOutside(Window window, in InputEvent input, DropContent? content)
    {
        if (_source is not null)
        {
            return;
        }

        if (input.Kind == InputEventKind.DragLeft)
        {
            if (_out is not null)
            {
                // The drag of the system goes on outside, so it has not ended.
                _data = null;
                Leave();
                return;
            }

            End(DropEffect.None);
            return;
        }

        var wasKnown = _data is not null;

        // There is one pointer: while the system drags what has gone out of the app, what comes back is that, and not something of another app.
        (_isFromOutside, _data) = _out is { } dragged ? (false, dragged.Data) : (true, GetData(content) ?? _data);
        try
        {
            MoveTo(window, input.Position, input.Target, input.Modifiers);
            if (input.Kind == InputEventKind.Dropped)
            {
                // The source hears of the drop here, and not of what the system says of it.
                _out = null;
                Drop(wasKnown);
            }
        }
        catch
        {
            End(DropEffect.None);
            throw;
        }

        static DragData? GetData(DropContent? content) => content switch
        {
            { Files: { Count: > 0 } files, Text: { } text } => new DragData(files, text) { Allowed = content.Allowed },
            { Files: { Count: > 0 } files } => new DragData(files) { Allowed = content.Allowed },
            { Text: { } text } => new DragData(text) { Allowed = content.Allowed },
            _ => null,
        };
    }

    public override void DraggedOut(Window window)
    {
        if (ReferenceEquals(window, _source) && _data is { } data)
        {
            // The system shows its own picture, and tells the end.
            _data = null;
            End(DropEffect.None);
            _out = (window, data);
        }
    }

    public override void DragOutEnded(Window window, DropEffect effect)
    {
        if (_out is { } dragged && ReferenceEquals(dragged.Window, window))
        {
            EndOut((effect & dragged.Data.Allowed) != 0 ? effect : DropEffect.None);
        }
    }

    public override void Cancel(Window window, bool isClosing)
    {
        try
        {
            if (ReferenceEquals(window, _source) || (isClosing && ReferenceEquals(window, _window) && _source is null && _out is null))
            {
                End(DropEffect.None);
            }
            else if (isClosing && ReferenceEquals(window, _window))
            {
                Leave();
            }
        }
        finally
        {
            if (isClosing && _flight is var (landing, _) && ReferenceEquals(landing, window))
            {
                // It has no further frame in which the picture comes to its place.
                EndLanding();
            }

            if (isClosing && _out is { } dragged && ReferenceEquals(dragged.Window, window))
            {
                // The end would come to a window that is gone.
                EndOut(DropEffect.None);
            }
        }
    }

    /// <summary>Finds what is dragged with the visual that was pressed.</summary>
    private static (Func<DragData?> Create, Visual Visual)? FindSource(Visual pressed)
    {
        for (var visual = pressed; visual is { UsesDrag: false }; visual = DragParts.GetAround(visual))
        {
            if (visual.Input?.Drag is DragParts { Source: { } source })
            {
                return visual.IsEffectivelyEnabled ? (source, visual) : null;
            }
        }

        return null;
    }

    private bool HandleKey(in InputEvent input)
    {
        if (input is { Kind: InputEventKind.KeyDown, Key: Key.Escape })
        {
            End(DropEffect.None);
            return true;
        }

        if (input.Modifiers != _modifiers)
        {
            _modifiers = input.Modifiers;
            Find();
        }

        // A key that was down before goes up where it went down.
        return input.Kind == InputEventKind.KeyDown;
    }

    private void Move(in InputEvent input)
    {
        _isOutside = _data?.Outside is { } outside && (input.TargetWindow == 0 ? outside.HoldsSource : _application.FindWindow(input.TargetWindow) is not { } other || !outside.HasPlaceIn(other));
        if (_isOutside)
        {
            Leave();
            _data!.Outside!.MoveOutside(input.Position);
        }
        else if (input.TargetWindow == 0 || (_data?.Target is { } first && ReferenceEquals(first.SystemWindow, _source) && _application.FindWindow(input.TargetWindow) is null))
        {
            // What hears each move also hears that the pointer has left the window.
            MoveTo(_source!, input.Position, input.Target, input.Modifiers);
        }
        else if (_application.FindWindow(input.TargetWindow) is { } window)
        {
            MoveTo(window, input.TargetPosition, input.Target, input.Modifiers);
        }
        else
        {
            Leave();
        }
    }

    private void MoveTo(Window window, PointF64 position, int target, KeyModifiers modifiers)
    {
        if (!ReferenceEquals(window, _window))
        {
            Leave();
            _window = window;
        }

        (_position, _modifiers) = (position, modifiers);
        var found = window.FindTarget(target);
        if (!ReferenceEquals(found, _found))
        {
            _found = found;
            (_hasNewOffers, _hasOpened) = (_hasNewOffers || _hasOpened, false);
            _opening.Stop();
            if (_data?.CreateOverlay is null && FindClosed() is not null)
            {
                _opening.Start();
            }
        }

        Find();
        _overlay?.Follow(_position);

        // A pane goes over the others, and not into them. So nothing in them scrolls or opens.
        if (_data?.CreateOverlay is not null || FindScroll(out _) is null)
        {
            _scrolling.Stop();
        }
        else if (!_scrolling.IsRunning)
        {
            _scrolling.Start();
        }
    }

    /// <summary>Finds who takes it at this place: the innermost visual that knows it and does not refuse.</summary>
    private void Find()
    {
        var last = _target;
        (_target, _refusal) = (null, null);
        if (_window is not { Application: not null } window)
        {
            last?.Leave();
            return;
        }

        try
        {
            for (var visual = _data?.Target is { } first && ReferenceEquals(first.SystemWindow, window) ? first : _found; visual is not null && _target is null; visual = DragParts.GetAround(visual))
            {
                if (visual.Input?.Drag is DragParts { Targets: { Count: > 0 } targets } && visual.IsEffectivelyEnabled && ReferenceEquals(visual.SystemWindow, window) && window.CanUse(visual))
                {
                    Ask(window, visual, targets);
                }
            }
        }
        catch
        {
            // Whoever ends the drag tells it that it has ended.
            _target = last;
            throw;
        }

        if (!ReferenceEquals(last, _target))
        {
            last?.Leave();
        }

        if (_target is null)
        {
            _data?.Outside?.Miss();
        }

        _target?.Enter(_event, _data);
        ShowMarks(window);
    }

    /// <summary>Asks the targets of a visual one after the other, until one takes it.</summary>
    private void Ask(Window window, Visual visual, List<DropTarget> targets)
    {
        for (var i = 0; i < targets.Count; i++)
        {
            if (!targets[i].TryFind(_data, out var content))
            {
                continue;
            }

            _event.Begin(visual, _position, _modifiers, _data?.Allowed ?? DropEffect.Copy, _isFromOutside, _application.KeyboardStyle);
            targets[i].Over(_event, _data, content);
            if (_event.Effect != DropEffect.None && ReferenceEquals(visual.SystemWindow, window))
            {
                (_target, _content) = (targets[i], content);
                return;
            }

            if (_event.Refusal is { } reason)
            {
                // It is not taken as something else either, such as the text of a document.
                _refusal = _refusal is { Reason: not null } ? _refusal : (visual, reason);
                return;
            }

            _refusal ??= (visual, null);
        }
    }

    private void ShowMarks(Window window)
    {
        // What the system drags has its picture, from another app or from this one, and needs only the marks.
        var (hasMark, isOfSystem) = (_target is not null, _source is null);
        if (_overlay is null && ReferenceEquals(_window, window))
        {
            _overlay = isOfSystem ? new DragOverlay(null) : _data?.CreateOverlay?.Invoke() ?? new DragOverlay(_data, _grip);
            _hasNewOffers = true;
            _layer = new Layer { Content = _overlay, IsPassive = true };
            _layer.Open(window);
        }

        if (_hasNewOffers && _overlay is { } marked && _data?.CreateOverlay is null)
        {
            marked.EndOffers();
            FindOffers(window, marked);
        }

        _hasNewOffers = false;
        Tell();
        if (hasMark)
        {
            _overlay?.Show(_event.Target, _event.HasRoom ? null : _event.Mark, _event.Effect);
        }
        else if (_refusal is var (refuser, reason))
        {
            _overlay?.Refuse(refuser, reason);
        }
        else
        {
            _overlay?.Show(null, null, DropEffect.None);
        }
    }

    /// <summary>Tells the targets that draw the drag by themselves what there is to show.</summary>
    private void Tell()
    {
        var offers = _overlay?.Offers ?? [];
        var (asked, reason) = _target is not null ? (_event.Target, null) : _refusal ?? default;
        var watcher = asked as IDropWatcher;
        if (_watcher is { } last && !ReferenceEquals(last, watcher))
        {
            _watcher = null;
            last.OnDrag(DropStage.None, null, null);
        }

        for (var i = 0; i < offers.Count; i++)
        {
            if (offers[i] is IDropWatcher offer && !ReferenceEquals(offer, watcher))
            {
                offer.OnDrag(DropStage.Offered, _data, null);
            }
        }

        // It can be one that nobody has found before, such as in the row of a list.
        _watcher = watcher;
        watcher?.OnDrag(_target is not null ? DropStage.Over : DropStage.Refused, _data, reason);
    }

    /// <summary>Finds all visuals in the window that know what is dragged. Those in the rows of a list are not asked: the list stands for them.</summary>
    private void FindOffers(Window window, DragOverlay overlay)
    {
        var offers = new List<Visual>();
        Add(window);
        foreach (var layer in window.Layers)
        {
            Add(layer);
        }

        overlay.Offers = offers;

        void Add(Visual visual)
        {
            if (!visual.IsPresent || !visual.IsEnabled)
            {
                return;
            }

            // The whole window needs no edge.
            if (!ReferenceEquals(visual, window) && visual.Input?.Drag is DragParts parts && window.CanUse(visual) && parts.Targets.Exists(target => target.TryFind(_data, out _)))
            {
                offers.Add(visual);
            }

            if (visual is not Controls.ItemRows)
            {
                foreach (var child in visual.UntrackedChildren)
                {
                    Add(child);
                }
            }
        }
    }

    /// <summary>What is dragged leaves its place.</summary>
    private void Lift(DragData data, Visual? visual, PointF64 position)
    {
        if (data.Rows is { } rows)
        {
            _grip = rows.FindPlace() is { } row ? new PointF64(Math.Clamp(position.X - row.Left, 0, row.Width), Math.Clamp(position.Y - row.Top, 0, row.Height)) : null;
            rows.Lift();
        }
        else if (data.CreateOverlay is null && visual is not null)
        {
            _dragged = visual;
            visual.GetEffects().IsLifted = true;
        }
    }

    /// <summary>What was lifted is at its place again.</summary>
    private void PutDown(DragData? data)
    {
        data?.Rows?.PutDown();
        if (_dragged is { } visual)
        {
            visual.GetEffects().IsLifted = false;
        }

        (_dragged, _grip) = (null, null);
    }

    /// <summary>The picture goes from the hand to a place in the window over which it is, and is gone then.</summary>
    /// <param name="layer">The layer with the picture.</param>
    /// <param name="overlay">The picture.</param>
    /// <param name="find">Finds the place after the next layout, or is <see langword="null"/> when there is none. Then the picture is gone at once. It is called without a picture and without motion too.</param>
    private void Land(Layer? layer, DragOverlay? overlay, Func<RectF64?>? find)
    {
        if (layer is null || overlay is null)
        {
            return;
        }

        overlay.Show(null, null, DropEffect.None);
        _landing = (layer, overlay);
        if (find is null || !layer.IsOpen || overlay.SystemWindow is not { } window)
        {
            EndLanding();
            return;
        }

        var motion = _application.ControlMotions.Room;
        var flies = overlay.HasPicture && motion != Motion.None;
        if (!flies)
        {
            // Whoever has taken it still marks what is new.
            EndLanding();
        }

        _flight = (window, window.Queue.Add(
            () =>
            {
                using var untracked = Run.Untracked();
                if (find() is { } place && _landing?.Overlay is { } flying)
                {
                    flying.Land(place, motion);
                }
                else
                {
                    EndLanding();
                }
            },
            Phase.Group.GetOrder(0)));
        if (!flies)
        {
            return;
        }

        _landed ??= new UITimer(motion.Duration, EndLanding);

        // A spring needs a little longer than its time until nobody sees the rest of its way.
        _landed.Interval = motion.GetDuration(_application.MotionSpeed) * 1.4;
        _landed.Start();
    }

    private void EndLanding()
    {
        var landing = _landing;
        _landing = null;
        _landed?.Stop();
        _flight?.Run.Dispose();
        _flight = null;
        landing?.Layer.Close();
        landing?.Overlay.Clear();
    }

    /// <summary>The user has let it go here.</summary>
    /// <param name="wasKnown">Whether the user has seen before what happens with it. A system that tells only now what it is has let them believe that it is taken.</param>
    private void Drop(bool wasKnown)
    {
        var (target, content, data) = (_target, _content, _data);
        if (_isOutside && data is { Outside: { } outside })
        {
            _data = null;
            End(DropEffect.None);
            var isDone = false;
            try
            {
                isDone = outside.DropOutside();
            }
            finally
            {
                data.Ended?.Invoke(isDone ? DropEffect.Move : DropEffect.None);
            }

            return;
        }

        if (target is null || content is null || data is null)
        {
            var (window, refusal) = (_window, wasKnown ? null : _refusal);
            End(DropEffect.None);
            if (refusal is (var visual, { } reason) && window?.Application is not null)
            {
                TellRefusal(window, visual, reason);
            }

            return;
        }

        // The marks go first: the app can open a dialog, or work for a while. A picture that is the pane itself goes back to its owner before the drop.
        var (layer, overlay, place) = data.CreateOverlay is null ? (_layer, _overlay, _window) : default;
        _data = null;
        if (layer is not null)
        {
            (_layer, _overlay) = (null, null);
        }

        var effect = DropEffect.None;
        Func<RectF64?>? landing = null;
        try
        {
            End(DropEffect.None, isDrop: true);
            var find = (_event.Target as IDropWatcher)?.WatchLanding() ?? (() => target.FindLanding(data));
            target.Drop(_event, data, content);
            effect = _event.Effect;
            landing = place?.Application is null ? null : find;
        }
        finally
        {
            _event.End();
            PutDown(data);
            try
            {
                data.Ended?.Invoke(effect);
            }
            finally
            {
                Land(layer, overlay, landing);
            }
        }
    }

    /// <summary>Says why something was not taken that nobody has refused before the user let it go.</summary>
    public static void TellRefusal(Window window, Visual visual, string reason)
    {
        (visual as IDropWatcher)?.OnRefused(reason);
        window.Announce(reason);
    }

    /// <summary>Nothing is dragged any more.</summary>
    /// <param name="effect">What the source hears.</param>
    /// <param name="isDrop">Whether the target gets it now, and still needs the event.</param>
    private void End(DropEffect effect, bool isDrop = false)
    {
        var (source, data, request) = (_source, _data, _request);
        (_source, _data, _rest, _request) = (null, null, null, null);
        if (source?.View is { } view)
        {
            view.IsDragging = false;
            view.DragOutContent = null;
        }

        EndLanding();
        var (layer, overlay) = data is null ? default : (_layer, _overlay);
        RectF64? home = null;
        try
        {
            // The keys of the items are code of the app. When it fails, the picture is gone at once.
            home = data is not null && ReferenceEquals(source, _window) ? FindHome(data, source) : null;
            if (home is not null)
            {
                (_layer, _overlay) = (null, null);
            }
        }
        finally
        {
            try
            {
                Leave();
            }
            finally
            {
                if (!isDrop)
                {
                    _event.End();
                }

                if (data is not null)
                {
                    PutDown(data);
                    try
                    {
                        TellEnd(source, data, request, effect);
                    }
                    finally
                    {
                        if (home is not null)
                        {
                            Land(layer, overlay, () => home);
                        }
                    }
                }
            }
        }
    }

    /// <summary>Finds from where something of the app was taken. Nobody has dropped it, so its picture goes back there.</summary>
    private RectF64? FindHome(DragData data, Window? source) => data.Rows is { } rows ? rows.FindPlace()
        : _dragged is { SystemWindow: { } window } visual && ReferenceEquals(window, source ?? _window) ? new RectF64(visual.GetPositionInWindow(), visual.Bind.Size.Peek()) : null;

    private void TellEnd(Window? source, DragData data, DragOutRequest? request, DropEffect effect)
    {
        if (source is not null && request?.TryWithdraw() == false)
        {
            // The window thread has just given it to the system, which tells the end.
            _out = (source, data);
            return;
        }

        if (source is null)
        {
            // Over a window of the app, it can be what the system drags.
            _out = null;
        }

        data.Ended?.Invoke(effect);
    }

    /// <summary>The drag of the system has ended.</summary>
    private void EndOut(DropEffect effect)
    {
        if (_out is not { } dragged)
        {
            return;
        }

        _out = null;
        try
        {
            PutDown(dragged.Data);
            if (_source is null)
            {
                // It can end over a window of the app, without another word of the system.
                _data = null;
                _event.End();
                Leave();
            }
        }
        finally
        {
            dragged.Data.Ended?.Invoke(effect);
        }
    }

    /// <summary>Gets what other applications can take: the files with a path and the text.</summary>
    private static DropContent? GetOutside(DragData data)
    {
        var files = data.Find<FileList>();
        var paths = files is null ? 0 : files.Count(static file => file.Path is not null);
        var text = data.Find<string>();
        if (paths == 0 && text is null)
        {
            return null;
        }

        return new DropContent
        {
            Files = paths == 0 ? null : paths == files!.Count ? files : new FileList(files.Where(static file => file.Path is not null)),
            Text = text,
            Allowed = data.Allowed,
        };
    }

    /// <summary>It is over no window of the application.</summary>
    private void Leave()
    {
        _opening.Stop();
        _scrolling.Stop();
        var (layer, overlay, target, watcher) = (_layer, _overlay, _target, _watcher);
        (_window, _found, _target, _content, _layer, _overlay, _refusal, _watcher) = (null, null, null, null, null, null, null, null);
        _hasOpened = false;
        target?.Leave();
        watcher?.OnDrag(DropStage.None, null, null);
        layer?.Close();
        overlay?.Clear();
    }

    /// <summary>Finds what opens when the pointer rests on it: a group that is closed, or a tab.</summary>
    private Visual? FindClosed()
    {
        for (var visual = _found; visual is not null; visual = visual.PlaceParent)
        {
            var semantics = default(Semantics);
            visual.Describe(ref semantics);
            if ((semantics.Actions & SemanticActions.Expand) != 0 || (semantics.Role == Role.Tab && (semantics.States & SemanticStates.Selected) == 0))
            {
                return visual.IsEffectivelyEnabled && _window!.CanUse(visual) ? visual : null;
            }

            if (semantics.Role is Role.Tab)
            {
                return null;
            }
        }

        return null;
    }

    private void OpenFound()
    {
        if (_window is not null && FindClosed() is { } closed)
        {
            var semantics = default(Semantics);
            closed.Describe(ref semantics);
            _hasOpened = true;
            closed.OnAction(new SemanticRequest((semantics.Actions & SemanticActions.Expand) != 0 ? SemanticActions.Expand : SemanticActions.Select, null, default));
        }
    }

    /// <summary>Finds what scrolls because the pointer is near its edge.</summary>
    /// <param name="speed">How far it scrolls in a second.</param>
    private ScrollViewer? FindScroll(out SizeF64 speed)
    {
        for (var visual = _found; visual is not null; visual = visual.PlaceParent)
        {
            var viewer = visual as ScrollViewer;
            if (viewer is null || !_window!.CanScroll(viewer))
            {
                continue;
            }

            var (origin, viewport, offset, max) = (viewer.GetPositionInWindow(), viewer.Viewport, viewer.Offset, viewer.MaxOffset);
            var x = EdgeScroll.GetSpeed(_position.X - origin.X, viewport.Left, viewport.Right);
            var y = EdgeScroll.GetSpeed(_position.Y - origin.Y, viewport.Top, viewport.Bottom);
            x = viewer.IsRightToLeft ? -x : x;
            speed = new SizeF64(EdgeScroll.CanScroll(x, offset.X, max.X) ? x : 0, EdgeScroll.CanScroll(y, offset.Y, max.Y) ? y : 0);
            if (speed != default)
            {
                return viewer;
            }
        }

        speed = default;
        return null;
    }

    private void Scroll()
    {
        if (FindScroll(out var speed) is not { } viewer)
        {
            _scrolling.Stop();
            return;
        }

        viewer.ScrollBy(speed.Width * EdgeScroll.Interval.TotalSeconds, speed.Height * EdgeScroll.Interval.TotalSeconds, Motion.None);
        try
        {
            Find();
        }
        catch
        {
            End(DropEffect.None);
            throw;
        }
    }
}
