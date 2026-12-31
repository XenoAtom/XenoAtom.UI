// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Text;
using System.Text.Json;

namespace XenoAtom.UI.Docking;

public partial class DockView
{
    private readonly List<NamedLayout> _layouts = [];

    /// <summary>Gets the name of the layout that is shown, or <see langword="null"/> when <see cref="AddLayout"/> was not called. A binding can read this.</summary>
    [Bindable]
    public partial string? LayoutName { get; private set; }

    /// <summary>Gets the names of all layouts, in the order in which they were added.</summary>
    public IReadOnlyList<string> LayoutNames
    {
        get
        {
            _ = LayoutsVersion;
            return [.. _layouts.Select(layout => layout.Name)];
        }
    }

    [Bindable]
    private partial int LayoutsVersion { get; set; }

    /// <summary>Adds a layout with a name, such as one for writing and one for a run. The first one is shown.</summary>
    /// <param name="name">The name. A layout that has it gets another default.</param>
    /// <param name="defaults">Where the panes are until the user moves them, and after <see cref="ResetLayout"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty.</exception>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the layout follows a function.</exception>
    public void AddLayout(string name, DockLayout defaults)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(defaults);
        VerifyAccess();
        if (FindLayout(name) is { } known)
        {
            known.Defaults = defaults;
            return;
        }

        _layouts.Add(new NamedLayout(name, defaults));
        LayoutsVersion++;
        if (_layouts.Count == 1)
        {
            Layout = defaults;
            LayoutName = name;
        }
    }

    /// <summary>
    /// Goes to another layout, such as when a run starts or ends. The tools go to their places there, and the documents stay as they are. The one before keeps what the user has changed in it.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>Whether there is such a layout.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the layout follows a function.</exception>
    public bool ShowLayout(string name)
    {
        VerifyAccess();
        if (FindLayout(name) is not { } next)
        {
            return false;
        }

        var current = Bind.Layout.Peek();
        if (FindLayout(Bind.LayoutName.Peek()) is { } old)
        {
            if (ReferenceEquals(old, next))
            {
                return true;
            }

            old.Current = current;
        }

        Go(next.Current, current);
        LayoutName = name;
        return true;
    }

    /// <summary>Brings all tools of the layout that is shown back to where the app has put them. The documents stay as they are. <see cref="Undo"/> takes it back.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the layout follows a function.</exception>
    public void ResetLayout()
    {
        VerifyAccess();
        if (FindLayout(Bind.LayoutName.Peek()) is { } layout)
        {
            var current = Bind.Layout.Peek();
            Change(layout.Defaults.WithDocumentsOf(current, IsDocument), panes: null);
        }
    }

    /// <summary>Writes all layouts with what the user has changed as JSON, for a file with what the app remembers.</summary>
    /// <returns>The text.</returns>
    public string SaveLayouts()
    {
        var buffer = new ArrayBufferWriter<byte>();
        var name = Bind.LayoutName.Peek();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true, MaxDepth = DockLayout.MaxDepth + 2 }))
        {
            writer.WriteStartObject();
            writer.WriteString("current", name);
            writer.WriteStartObject("layouts");
            foreach (var layout in _layouts)
            {
                writer.WritePropertyName(layout.Name);
                (layout.Name == name ? Bind.Layout.Peek() : layout.Current).WriteTo(writer);
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>
    /// Reads what <see cref="SaveLayouts"/> has written. Call it after <see cref="AddLayout"/>: tools that are new since then get the place of their default layout, and a layout with a name
    /// that the app does not have any more is left out. One that the text does not have stays as it is.
    /// </summary>
    /// <param name="json">The text, or <see langword="null"/> for none.</param>
    /// <returns>Whether it had a layout for the app. Otherwise all layouts are as before.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the layout follows a function.</exception>
    public bool LoadLayouts(string? json)
    {
        VerifyAccess();
        if (!CanChange)
        {
            throw new InvalidOperationException("The layout follows a function, so nothing else can change it.");
        }

        if (json is null)
        {
            return false;
        }

        var read = new List<(NamedLayout Layout, DockLayout Current)>();
        var current = default(string);
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = DockLayout.MaxDepth + 2 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("layouts", out var layouts) || layouts.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            current = root.TryGetProperty("current", out var name) && name.ValueKind == JsonValueKind.String ? name.GetString() : null;
            foreach (var entry in layouts.EnumerateObject())
            {
                if (FindLayout(entry.Name) is { } known)
                {
                    read.Add((known, DockLayout.Parse(entry.Value.GetRawText()).WithNewToolsOf(known.Defaults)));
                }
            }
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or ArgumentException)
        {
            // The other two say that there is half of a letter.
            return false;
        }

        if (read.Count == 0)
        {
            return false;
        }

        foreach (var (layout, saved) in read)
        {
            layout.Current = saved;
        }

        var last = FindRead(Bind.LayoutName.Peek());
        if ((FindRead(current) ?? last) is { } shown)
        {
            if (last is null && FindLayout(Bind.LayoutName.Peek()) is { } left)
            {
                left.Current = Bind.Layout.Peek();
            }

            Layout = shown.Current;
            LayoutName = shown.Name;
            _changes.Clear();
            ChangeCount = 0;
        }

        return true;

        // Without the one that was shown at that time, all goes on as it is.
        NamedLayout? FindRead(string? name) => read.Find(entry => entry.Layout.Name == name).Layout;
    }

    /// <summary>Takes what the user has changed in the layouts of the view that this one replaces while somebody writes the app.</summary>
    private void TakeLayouts(DockView old)
    {
        foreach (var layout in _layouts)
        {
            if (old.FindLayout(layout.Name) is { } known && known.Defaults.Equals(layout.Defaults))
            {
                layout.Current = known.Current;
            }
        }

        if (FindLayout(old.Bind.LayoutName.Peek()) is { } shown)
        {
            LayoutName = shown.Name;
        }
    }

    private void Go(DockLayout next, DockLayout current)
    {
        // A change in one layout means nothing in the other one.
        _changes.Clear();
        ChangeCount = 0;
        Layout = next.WithDocumentsOf(current, IsDocument);
    }

    // What the app does not know is a tool of a plugin, unless it stands among the documents.
    private bool IsDocument(DockKey key) => Find(key) is { } pane ? pane.IsDocument : Bind.Layout.Peek() is var layout && layout.SideOf(key) is null && layout.GroupOf(key) is not null;

    /// <summary>Gets whether a tool that is not shown now comes back with another layout. It keeps its content.</summary>
    private bool IsInOtherLayout(DockKey key) => _panes.GetValueOrDefault(key) is { IsDocument: false } && _layouts.Exists(layout => layout.Current.GroupOf(key) is not null);

    private NamedLayout? FindLayout(string? name) => _layouts.Find(layout => layout.Name == name);

    /// <summary>A layout with a name.</summary>
    private sealed class NamedLayout(string name, DockLayout defaults)
    {
        public string Name => name;

        public DockLayout Defaults { get; set; } = defaults;

        /// <summary>Gets or sets how the user has left it.</summary>
        public DockLayout Current { get; set; } = defaults;
    }
}
