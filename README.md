# KidzDev Unity State Machine

Production-grade state machine for Unity — synchronous and UniTask-async flavors, an optional transition graph with per-edge guards, a `QueueLatest` policy for button-mash safety, and hard no-state-collapse guarantees.

## Install

Add to your project's `Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.kidzdev.unity.state-machine": "https://github.com/knabsiraphop/kidzdev-unity-state-machine.git#v1.0.0"
  }
}
```

> UniTask (`com.cysharp.unitask`) is a required dependency. Add the OpenUPM scoped registry if it is not already present.

## Quick start — Sync

```csharp
enum AppState { Menu, Gameplay }

var sm = new StateMachineBuilder<AppState>()
    .AddState(AppState.Menu,    onEnter: ShowMenu,  onExit: HideMenu)
    .AddState(AppState.Gameplay, onEnter: ShowHud,  onExit: HideHud,  onTick: UpdateGame)
    .Permit(AppState.Menu, AppState.Gameplay)
    .Permit(AppState.Gameplay, AppState.Menu)
    .EnableLogging()
    .Build();

sm.Start(AppState.Menu);

// In Update:
sm.Tick();

// Transition (blocked if not in the declared graph):
sm.Change(AppState.Gameplay);
bool changed = sm.TryChange(AppState.Gameplay); // returns false if blocked
```

## Quick start — Async (UniTask)

```csharp
enum AppScreen { Menu, Settings, Gameplay, Pause }

var asm = new AsyncStateMachineBuilder<AppScreen>()
    .AddState(new MenuScreenState())
    .AddState(AppScreen.Settings,
        onEnter: ct => FadeIn(settingsPanel, ct),
        onExit:  ct => FadeOut(settingsPanel, ct))
    .Permit(AppScreen.Menu, AppScreen.Settings)
    .Permit(AppScreen.Settings, AppScreen.Menu)
    .WithFallback(AppScreen.Menu)
    .WithPolicy(TransitionPolicy.QueueLatest) // latest button press wins during a fade
    .EnableLogging()
    .Build();

await asm.StartAsync(AppScreen.Menu, destroyCancellationToken);

// Wire buttons:
goToSettingsButton.onClick.AddListener(
    () => asm.ChangeAsync(AppScreen.Settings, ct: destroyCancellationToken).Forget());

// In Update:
asm.Tick();

// Dispose in OnDestroy (cancels in-flight transition, disposes IDisposable states):
asm.Dispose();
```

## State objects

Implement `IState<TState>` (sync) or `IAsyncState<TState>` (async) for states that need a class:

```csharp
class MenuState : IAsyncState<AppScreen>
{
    public AppScreen Key => AppScreen.Menu;

    public async UniTask EnterAsync(CancellationToken ct)
    {
        await FadeIn(menuPanel, ct);
    }

    public async UniTask ExitAsync(CancellationToken ct)
    {
        await FadeOut(menuPanel, ct);
    }

    public void Tick() { }
}
```

## Production guarantees

| Guarantee | How |
|---|---|
| No null `Current` after start | Revert to previous / fallback on any failure; sentinel is `TState?` not `default(T)` |
| Balanced Enter/Exit | Old Exit → commit → new Enter as one `try/finally` unit |
| Re-entrancy is never recursion | `IsTransitioning` flag set before first `await`; re-entrant calls are rejected or queued |
| Bounded fallback recovery | One hop only; if fallback Enter also throws, machine logs + surfaces the exception |
| Button-mash safety | `TransitionPolicy.QueueLatest` — latest-wins, intermediate requests dropped, drained iteratively |
| Clean disposal | `IDisposable` machine cancels in-flight work and disposes all `IDisposable` states |

## Transition graph

By default all transitions are permitted. Opt in to a restricted graph:

```csharp
builder
    .Permit(AppScreen.Menu, AppScreen.Settings, AppScreen.Gameplay)
    .Permit(AppScreen.Settings, AppScreen.Menu)
    .Permit(AppScreen.Gameplay, AppScreen.Pause)
    .Permit(AppScreen.Pause, AppScreen.Gameplay, AppScreen.Menu);
```

Add a condition to a specific edge:

```csharp
builder.Permit(AppScreen.Gameplay, AppScreen.Pause, guard: () => !isTutorial);
```

## Thread safety

The machine is **not thread-safe** across OS threads. It is frame-and-await-reentrancy safe on the Unity main thread, which is the intended runtime environment.

## Samples

Import either sample via **Package Manager → KidzDev Unity State Machine → Samples**.

### Async UI Flow

![Async UI Flow demo](Documentation~/async-ui-flow.gif)

Four UI panels (MainMenu, Settings, Gameplay, Pause) driven by `AsyncStateMachine<AppScreen>`. Each transition is async work — a 300 ms `CanvasGroup` fade that runs inside `EnterAsync`/`ExitAsync`. The machine awaits the fade before the next panel appears.

**What to observe:**
- Panels fade in/out smoothly on every transition.
- Click **Settings → Play** — that edge is intentionally absent from the graph. The machine logs a blocked-transition warning and stays on Settings; no crash, no state corruption.
- Mash the **Pause** button rapidly while a fade is in progress. `TransitionPolicy.QueueLatest` coalesces all intermediate presses to the last one — no chained animation queue, no corrupted state.
- Dispose happens automatically in `OnDestroy`; any in-flight fade is cancelled cleanly.

### Sync AI Behavior

![Sync AI Behavior demo](Documentation~/sync-ai-behavior.gif)

A top-down guard enemy driven by `StateMachine<AiState>` with four states: Patrol → Chase → Attack → Flee. All transitions are instant; per-state logic runs each frame in `Tick()`. No `UniTask`, no `CancellationToken` — because none are needed.

**What to observe:**
- Guard (**blue capsule**) patrols waypoints while the target stays outside the yellow **detect ring** (radius 8).
- Target enters the detect ring → guard turns **yellow** and chases.
- Target enters the red **attack ring** (radius 3.5) → guard turns **red** and drains health.
- Health drops below 40 % → `Chase/Attack → Flee` edge fires (guard predicate); guard turns **green** and runs until it reaches **safe range**.
- Bottom-left HUD shows current state name and live HP. Bottom-right log shows every timestamped transition. Top-right legend maps colors to states.

## Authorship

Built with [Claude Code](https://claude.com/claude-code), Anthropic's AI coding agent: the design, direction, and review are human ([@knabsiraphop](https://github.com/knabsiraphop)); most of the implementation code was written by Claude under that direction. All code is original — nothing copied from or bundled with third-party sources.
