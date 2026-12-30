// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Interop;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.AccessKit.Tests;

/// <summary>A bridge whose adapter is an <see cref="AccessModel"/>. Where the library is there, it also makes each update for AccessKit.</summary>
internal sealed class ModelBridge : IScreenReaderBridge
{
    private static readonly bool s_hasLibrary = accesskit.TryLoad();

    public List<ModelAdapter> Windows { get; } = [];

    /// <summary>Gets or sets whether a reader is there from the start.</summary>
    public bool IsActive { get; init; } = true;

    /// <summary>Gets or sets whether the reader is one of Linux.</summary>
    public bool IsForLinux { get; init; }

    public ModelAdapter Window => Windows.Single();

    /// <summary>Gets the first thing that was wrong. An app without a handler for errors only writes it into its log.</summary>
    public Exception? Failure { get; private set; }

    public IScreenReaderWindow Connect(in NativeWindow window, IWindowSemantics semantics)
    {
        var result = new ReaderWindow(semantics, number =>
        {
            var adapter = new ModelAdapter(number, s_hasLibrary, failure => Failure ??= failure);
            Windows.Add(adapter);
            return adapter;
        }, IsForLinux);
        if (IsActive)
        {
            result.Activate();
        }

        return result;
    }
}

internal sealed class ModelAdapter(nint number, bool hasLibrary, Action<Exception> fail) : SystemAdapter
{
    private readonly nint _number = number;

    public AccessModel Model { get; private set; } = new();

    public List<AccessUpdate> Updates { get; } = [];

    public bool IsActive { get; private set; }

    public bool HasEnded { get; private set; }

    public Exception? Failure { get; set; }

    public ReaderWindow? Reader => ReaderWindow.Find(_number);

    /// <summary>The reader comes back, and AccessKit has nothing any more.</summary>
    public void Restart()
    {
        Reader!.Deactivate();
        Model = new AccessModel();
        Reader.Activate();
    }

    public override void Update()
    {
        if (Failure is { } failure)
        {
            Reader!.Fail(failure);
            return;
        }

        try
        {
            var update = Reader!.TakeUpdate();
            Updates.Add(update);
            Model.Apply(update);
            if (hasLibrary)
            {
                accesskit.accesskit_tree_update_free(NodeWriter.Write(update));
            }

            Model.CheckSame(Reader.TakeWhole());
        }
        catch (Exception exception)
        {
            fail(exception);
            throw;
        }
    }

    public override void SetActive(bool isActive) => IsActive = isActive;

    public override void Dispose() => HasEnded = true;
}
