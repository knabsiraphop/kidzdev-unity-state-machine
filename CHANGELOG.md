# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 2026-06-21

### Changed
- Promoted to stable 1.0.0 — API is considered production-ready.

## [0.1.0] - 2026-06-21

### Added
- `IStateCore<TState>` base interface (`Key`, `Tick`).
- `IState<TState>` sync state interface (`Enter`, `Exit`).
- `IAsyncState<TState>` async state interface (`EnterAsync`, `ExitAsync` with `CancellationToken`).
- `DelegateState<TState>` — closure adapter for sync states; no class required for simple states.
- `DelegateAsyncState<TState>` — closure adapter for async states.
- `TransitionPolicy` enum (`Reject`, `QueueLatest`) controlling behavior when `ChangeAsync` is called while a transition is already in flight.
- `StateMachineBase<TState, TStateObj>` — shared bookkeeping: state registry, optional transition graph (`Permit`/`Forbid`/`CanTransition`), per-edge guard predicates, `Current`/`Previous` as nullable, `IsTransitioning`, `Tick`, logging, and state-changed events.
- `StateMachine<TState>` — synchronous machine with `Start`, `Change`, and `TryChange`. Re-entrant calls during transition are logged and rejected; `try/finally` guarantees the transition guard is always cleared.
- `AsyncStateMachine<TState>` — UniTask-async machine with `StartAsync` and `ChangeAsync`. Implements `QueueLatest` draining loop, drx-style recovery (Exit fails → stay; Enter fails → one fallback hop), bounded fallback to prevent infinite recovery, and `IDisposable` cleanup via a linked `CancellationTokenSource`.
- `StateMachineBuilder<TState>` and `AsyncStateMachineBuilder<TState>` — fluent builders supporting state-object and delegate-state overloads, `Permit`/`WithFallback`/`EnableLogging`.
- `StateMachineRunner` — optional `MonoBehaviour` that calls a bound `Action` in `Update`, intended for pumping `machine.Tick`.
- Demo sample: `AppScreen` enum, `ScreenState` (`IAsyncState` with CanvasGroup fade), `UiFlowController` wiring four UI panels through an `AsyncStateMachine` with a legal transition graph and `TransitionPolicy.QueueLatest`.
