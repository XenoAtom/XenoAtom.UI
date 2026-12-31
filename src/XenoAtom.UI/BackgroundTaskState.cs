// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>Whether a <see cref="BackgroundTask"/> still works, or how it has ended. A view decides with it what to show, such as a button that tries it again.</summary>
public enum BackgroundTaskState
{
    /// <summary>It works.</summary>
    Running,

    /// <summary>Somebody has canceled it, and it has not ended yet.</summary>
    Canceling,

    /// <summary>It has done all of its work.</summary>
    Done,

    /// <summary>It has ended because somebody has canceled it.</summary>
    Canceled,

    /// <summary>It has ended with an error, see <see cref="BackgroundTask.Error"/>. <see cref="BackgroundTask.TryAgain"/> starts it once more.</summary>
    Failed,
}
