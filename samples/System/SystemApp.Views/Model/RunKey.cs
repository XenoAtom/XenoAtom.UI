// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace SystemApp.Model;

/// <summary>One run of a program. The system gives an id again when its process has ended, so the id alone can mean another program a moment later.</summary>
/// <param name="Id">The id of the process.</param>
/// <param name="Started">When it was started.</param>
public readonly record struct RunKey(int Id, DateTimeOffset Started);

/// <summary>What stays the same in the list: a service keeps its row when it starts again, and a process is one run.</summary>
/// <param name="Service">The name of a service, or <see langword="null"/>.</param>
/// <param name="Run">The run of a process that is no service. When nobody may read its start, there is only the id.</param>
public readonly record struct EntryKey(string? Service, RunKey Run);
