// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

// The classes do not depend on each other, and each test has an app of its own. Most of the time goes into waiting for other processes.
[assembly: Parallelize(Workers = 3, Scope = ExecutionScope.ClassLevel)]
