# Async UI Flow

Demonstrates **when to use `AsyncStateMachine<T>`**: transitions that take time.

Each screen fades in/out over a configurable duration. The state machine awaits
`EnterAsync`/`ExitAsync` on every hop, so the panel fade is the transition itself —
not something bolted on after.

## What it shows

| Feature | Where |
|---|---|
| CanvasGroup fade in/out per state | `ScreenState.EnterAsync` / `ExitAsync` |
| Legal transition graph (illegal jumps blocked + logged) | `UiFlowController.Awake` — `.Permit(...)` calls |
| `QueueLatest` mash-safety | Builder `.WithPolicy(TransitionPolicy.QueueLatest)` |
| Fallback to MainMenu on Enter failure | Builder `.WithFallback(AppScreen.MainMenu)` |
| Disposal on scene unload | `UiFlowController.OnDestroy` → `_sm.Dispose()` |

## Screen flow

```
MainMenu ──► Settings
    │              │
    │              └──► MainMenu
    │
    └──► Gameplay ◄──► Pause
                          │
                          └──► MainMenu
```

`Settings → Gameplay` is intentionally NOT declared — clicking that path logs a
warning and the machine stays on Settings.

## Why async here?

The work *is* the transition: a 250 ms CanvasGroup fade that must finish before
the next screen appears. There is no synchronous equivalent without awkward
coroutine management. `EnterAsync` / `ExitAsync` express this directly.

**Contrast with `SyncAiBehavior`**: those states have no async work to do —
all behavior runs in `Tick()` each frame, and transitions are instant.

## Rapid-press test

Click buttons quickly during a fade. `QueueLatest` coalesces all intermediate
presses to the last one — no chained animation queue, no corrupted state.
