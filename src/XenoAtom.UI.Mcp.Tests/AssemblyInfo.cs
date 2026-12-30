// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

// The tests do not depend on each other: each one has an app of its own. Most of the time goes into waiting for other processes.
[assembly: Parallelize(Workers = 6, Scope = ExecutionScope.MethodLevel)]
