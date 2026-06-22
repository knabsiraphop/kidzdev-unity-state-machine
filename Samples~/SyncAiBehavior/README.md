# Sync AI Behavior

Demonstrates **when to use `StateMachine<T>`**: transitions are instant, all
per-state work runs in `Tick()` every frame.

A guard enemy cycles through `Patrol → Chase → Attack → Flee` based on distance
to a self-moving target and its own health. No `await`, no `CancellationToken`,
no `UniTask` — because none are needed.

## What it shows

| Feature | Where |
|---|---|
| Sync state objects (`IState<T>`) | `PatrolState`, `ChaseState`, `AttackState`, `FleeState` |
| Per-frame behavior in `Tick()` | Each state moves/faces/pulses inside `Tick()` |
| Instant transitions via `TryChange` | `GuardAgent.Update` — reads distance/health, calls `TryChange` |
| Legal transition graph | `GuardAgent.Awake` — `.Permit(...)` calls |
| Guard predicate on Flee edges | `.Permit(Chase, Flee, guard: () => Health < threshold)` |
| `StateMachineRunner`-free (manual Tick) | `GuardAgent.Update` calls `_sm.Tick()` directly |
| Self-running demo | `AutoTarget` moves the player — no input needed |

## State transitions

```
Patrol ──spotted──► Chase ──in range──► Attack
  ▲                  │  ▲                  │
  │                  │  └────out of range───┘
  └──safe──  Flee ◄──┴── health < 35% (guard predicate)
```

The **Flee guard** is the key teaching moment: calling `_sm.TryChange(Flee)` while
health is fine returns `false` — the machine's declared graph blocks it. The guard
is a pure predicate evaluated on every `CanTransition` check, with no side effects.

## Why sync here?

`Change()` returns synchronously. There is nothing to await — the guard just
moves a Transform. Adding `UniTask`/`CancellationToken` would be noise with no
benefit.

**Contrast with `AsyncUiFlow`**: those transitions *are* async work (a 250 ms
fade). Sync states would require coroutines to achieve the same effect.

## Watching the demo

Enter Play mode. The guard (capsule) patrols blue → turns yellow chasing the
sphere → turns red attacking → turns green fleeing when health drops below 35%.
Health regenerates during Patrol/Flee, drains during Attack, then the cycle repeats.
Check the Console for `[StateMachine<AiState>]` log lines on each transition.
