// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static XenoAtom.Interop.accesskit;

namespace XenoAtom.UI.AccessKit;

/// <summary>
/// What AccessKit calls. The pointer is the number of a <see cref="ReaderWindow"/> and never an address, because a call can come after the window has closed. No
/// exception goes back to AccessKit: it would end the process.
/// </summary>
internal static unsafe class NativeCallbacks
{
    /// <summary>Somebody wants the tree. There is none yet, so the answer is that it comes later. The window thread is not held up.</summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    public static accesskit_tree_update OnActivation(void* number)
    {
        Do((nint)number, static window => window.Activate());
        return default;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    public static void OnDeactivation(void* number) => Do((nint)number, static window => window.Deactivate());

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    public static void OnAction(accesskit_action_request* request, void* number)
    {
        try
        {
            ReaderWindow.Find((nint)number)?.Act(ReaderAction.Create(*request));
        }
        catch (Exception exception)
        {
            ReaderWindow.Find((nint)number)?.Fail(exception);
        }
        finally
        {
            accesskit_action_request_free(request);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    public static accesskit_tree_update OnUpdate(void* number)
    {
        // Only Update() of the window leads here, so it is there.
        var window = ReaderWindow.Find((nint)number)!;
        try
        {
            return NodeWriter.Write(window.TakeUpdate());
        }
        catch (Exception exception)
        {
            // AccessKit wants an update now. This one has only the window.
            window.Fail(exception);
            return NodeWriter.Write(AccessUpdate.Empty);
        }
    }

    private static void Do(nint number, Action<ReaderWindow> action)
    {
        if (ReaderWindow.Find(number) is not { } window)
        {
            return;
        }

        try
        {
            action(window);
        }
        catch (Exception exception)
        {
            window.Fail(exception);
        }
    }
}
