# State Machine Demo

Demonstrates async UI screen transitions driven by `AsyncStateMachine<AppScreen>`.

## What it shows

| Feature | Where |
|---|---|
| CanvasGroup fade in/out per state | `ScreenState.EnterAsync` / `ExitAsync` |
| Legal transition graph (illegal jumps blocked) | `UiFlowController.Awake` — `.Permit(...)` calls |
| `QueueLatest` mash-safety | Builder `.WithPolicy(TransitionPolicy.QueueLatest)` |
| Fallback to MainMenu on failure | Builder `.WithFallback(AppScreen.MainMenu)` |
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

`Settings → Gameplay` is intentionally NOT declared — clicking that path logs a warning
and the machine stays on Settings. Check the Console.

## Scene setup

1. Create a **Canvas** (Screen Space — Overlay).
2. Add four child panels, each with a **CanvasGroup** component:
   - `MainMenuPanel` — add buttons: **Settings**, **Play**
   - `SettingsPanel` — add button: **Back**
   - `GameplayPanel` — add button: **Pause**
   - `PausePanel` — add buttons: **Resume**, **Menu**
3. Add a **UiFlowController** MonoBehaviour to the Canvas root.
4. Wire each panel and button reference in the Inspector.
5. Enter Play mode.

## Rapid-press test

During a fade, click a different button — the machine will finish the current fade then
apply the last-pressed target (not animate through every intermediate press).
