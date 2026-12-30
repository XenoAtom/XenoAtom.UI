---
title: "Stabilize the test for an ineffective platform Wake"
kind: problem
status: pending
created: 2026-12-30
summary: "The 60 ms polling case passed a deliberately broken platform once during a full Release run and behaved as expected on a focused rerun."
---

## Why
In a Release run of `dotnet test -c Release --disable-build-servers -m:4 --no-build`, `PlatformFlawTests.WakeThatDoesNothing_IsFound (60)` failed at line 97 because no TestFailedException was thrown. The checked suite passed and a focused rerun passed. The platform ignores Wake. One wait that happens to end within 15 ms of the waker's timestamp can satisfy the check.

## What to do
Keep the test able to distinguish polling from an actual wake under scheduling delays. Verify it against the working and deliberately broken platforms under load.

## Where
- `src/XenoAtom.UI.Tests/PlatformFlawTests.cs`, lines 32–35 and 97
- `src/XenoAtom.UI.Testing/PlatformTests.cs`, lines 96–140
