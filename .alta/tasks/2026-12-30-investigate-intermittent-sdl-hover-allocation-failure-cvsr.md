---
title: "Investigate intermittent SDL hover allocation failure"
kind: problem
status: pending
created: 2026-12-30
summary: "The unmodified Release suite measured 816 allocated bytes on the window thread once. The same binaries passed on the next run."
---

## Why
At `756b996` on macOS, `Hover_AllocatesNothingOnBothThreads` failed with 816 bytes instead of zero in a full `dotnet test --no-build -c Release` run from src. The next run passed. This measures a counter window with no popup.

## What to do
Identify the allocation during the measured 100 moves and determine whether it belongs to the test or the window loop. Preserve the steady-state zero allocation check.

## Where
`src/XenoAtom.UI.Sdl.Tests/SdlTests.cs` lines 113–155 and `PlayedPlatform.cs`.
