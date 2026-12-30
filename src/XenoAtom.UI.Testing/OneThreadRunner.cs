// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Testing;

/// <summary>Runs an application with its windows on the thread of the test.</summary>
internal sealed class OneThreadRunner(TestPlatform platform, ApplicationInfo info, Func<Window> create) : ITestRunner
{
    private readonly ApplicationRunner _runner = new(platform, info, create);

    public bool IsRunning => _runner.IsRunning;

    public bool HasWork => platform.HasWork || _runner.HasWork;

    public bool HasFailed => false;

    public long AllocatedByWindowThread => 0;

    public bool IsRestless { get; set; }

    public void Turn() => _runner.Turn();

    public void Wake() => platform.Wake();

    public void WaitForWork(TimeSpan timeout) => platform.WaitForWake(timeout);

    public void Dispose() => _runner.Dispose();
}
