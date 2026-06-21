using System;
using System.Collections.Generic;
using UnityEngine;

namespace KidzDev.Unity.StateMachine
{
    /// <summary>
    /// Shared bookkeeping for <see cref="StateMachine{TState}"/> and <see cref="AsyncStateMachine{TState}"/>.
    /// Manages the state registry, optional transition graph, events, logging, and the allocation-free
    /// <see cref="Tick"/> path.
    /// </summary>
    /// <typeparam name="TState">Enum identifying states. Must be a value-type enum.</typeparam>
    /// <typeparam name="TStateObj">State object type; either <see cref="IState{TState}"/> or <see cref="IAsyncState{TState}"/>.</typeparam>
    /// <remarks>
    /// <b>Thread safety:</b> this class is designed for the Unity main thread only. It is
    /// frame-and-await-reentrancy safe but is not guarded against concurrent OS-thread access.
    /// </remarks>
    public abstract class StateMachineBase<TState, TStateObj>
        where TState : struct, Enum
        where TStateObj : class, IStateCore<TState>
    {
        private readonly Dictionary<TState, TStateObj> _states = new Dictionary<TState, TStateObj>();

        // null = permit-all; non-null = restricted to declared edges
        private Dictionary<TState, HashSet<TState>> _allowedTransitions;
        private Dictionary<(TState from, TState to), Func<bool>> _guards;

        /// <summary>Cached reference to the current state object; avoids a dictionary lookup every frame in <see cref="Tick"/>.</summary>
        protected TStateObj _currentStateObj;

        // ── Public state ─────────────────────────────────────────────────────────────

        /// <summary>
        /// The key of the currently active state, or <c>null</c> if the machine has not been started.
        /// Never <c>null</c> after a successful <c>Start</c>/<c>StartAsync</c>.
        /// </summary>
        public TState? Current { get; protected set; }

        /// <summary>The key of the state that was active before the most recent transition, or <c>null</c> on first start.</summary>
        public TState? Previous { get; protected set; }

        /// <summary><c>true</c> while a transition is in progress. <see cref="Tick"/> is skipped during this time.</summary>
        public bool IsTransitioning { get; protected set; }

        /// <summary>When <c>true</c>, the machine emits diagnostic messages via <see cref="LogHandler"/> or <see cref="Debug.Log"/>.</summary>
        public bool EnableLogging { get; set; }

        /// <summary>
        /// Optional custom log sink. When set and <see cref="EnableLogging"/> is <c>true</c>, all messages are
        /// routed here instead of <see cref="Debug.Log"/>. Useful for in-game consoles or structured logging.
        /// </summary>
        public Action<string> LogHandler { get; set; }

        // ── Events ────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Fired after a transition completes. Parameters are (from, to).
        /// Fires while <see cref="IsTransitioning"/> is <c>true</c>; re-entrant <c>Change</c>/<c>ChangeAsync</c>
        /// calls from this handler will be rejected or queued per the active policy.
        /// Not raised by <c>Start</c>/<c>StartAsync</c> (there is no prior state to report as <c>from</c>).
        /// </summary>
        public event Action<TState, TState> OnStateChanged;

        /// <summary>
        /// Fired after the new state's Enter/EnterAsync completes successfully.
        /// Fires while <see cref="IsTransitioning"/> is <c>true</c>.
        /// </summary>
        public event Action<TState> OnStateEntered;

        /// <summary>
        /// Fired after the current state's Exit/ExitAsync completes successfully.
        /// Fires while <see cref="IsTransitioning"/> is <c>true</c>.
        /// </summary>
        public event Action<TState> OnStateExited;

        // ── Fallback ──────────────────────────────────────────────────────────────────

        /// <summary>
        /// The key of the fallback state, or <c>null</c> if none is set.
        /// Used by <see cref="AsyncStateMachine{TState}"/> for Enter-failure recovery.
        /// </summary>
        protected TState? FallbackKey { get; private set; }

        // ── Registration ──────────────────────────────────────────────────────────────

        /// <summary>
        /// Registers a state object with the machine. Must be called before <c>Start</c>/<c>StartAsync</c>.
        /// </summary>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="state"/> is <c>null</c>.</exception>
        /// <exception cref="InvalidOperationException">Thrown if a state with the same key is already registered.</exception>
        public void Register(TStateObj state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (_states.ContainsKey(state.Key))
                throw new InvalidOperationException($"State '{state.Key}' is already registered.");
            _states[state.Key] = state;
        }

        /// <summary>
        /// Designates a fallback state used for Enter-failure recovery.
        /// Only consumed by <see cref="AsyncStateMachine{TState}"/>; has no effect on
        /// <see cref="StateMachine{TState}"/>. The key must already be registered.
        /// </summary>
        /// <exception cref="KeyNotFoundException">Thrown if the key is not yet registered.</exception>
        public void SetFallback(TState key)
        {
            if (!_states.ContainsKey(key))
                throw new KeyNotFoundException($"Fallback state '{key}' must be registered before calling SetFallback.");
            FallbackKey = key;
        }

        // ── Transition graph ─────────────────────────────────────────────────────────

        /// <summary>
        /// Declares one or more legal transitions from <paramref name="from"/>.
        /// Calling this at least once activates the restricted graph; any transition not declared
        /// (directly or via <see cref="Permit(TState,TState,Func{bool})"/>) will be blocked.
        /// </summary>
        public void Permit(TState from, params TState[] to)
        {
            if (to == null || to.Length == 0) return;
            _allowedTransitions ??= new Dictionary<TState, HashSet<TState>>();
            if (!_allowedTransitions.TryGetValue(from, out var set))
            {
                set = new HashSet<TState>();
                _allowedTransitions[from] = set;
            }
            for (int i = 0; i < to.Length; i++) set.Add(to[i]);
        }

        /// <summary>
        /// Declares a legal transition from <paramref name="from"/> to <paramref name="to"/> with an
        /// additional runtime guard. The transition is only permitted when <paramref name="guard"/> returns <c>true</c>.
        /// </summary>
        /// <remarks>
        /// <paramref name="guard"/> is probed on every <c>CanTransition</c> check and must be
        /// <b>pure / side-effect-free</b> — it may be evaluated more than once per transition attempt.
        /// </remarks>
        public void Permit(TState from, TState to, Func<bool> guard)
        {
            if (guard == null) throw new ArgumentNullException(nameof(guard));
            Permit(from, to);
            _guards ??= new Dictionary<(TState, TState), Func<bool>>();
            _guards[(from, to)] = guard;
        }

        /// <summary>
        /// Removes one or more previously declared edges from the transition graph.
        /// Has no effect if the graph is in permit-all mode or if the edge was not declared.
        /// </summary>
        public void Forbid(TState from, params TState[] to)
        {
            if (_allowedTransitions == null || to == null) return;
            if (!_allowedTransitions.TryGetValue(from, out var set)) return;
            for (int i = 0; i < to.Length; i++)
            {
                set.Remove(to[i]);
                _guards?.Remove((from, to[i]));
            }
        }

        /// <summary>
        /// Returns <c>true</c> if the transition from <paramref name="from"/> to <paramref name="to"/> is
        /// currently permitted. Checks the declared graph (if any) and the per-edge guard (if any).
        /// Always returns <c>true</c> when no edges have been declared (permit-all mode).
        /// </summary>
        public bool CanTransition(TState from, TState to)
        {
            if (_allowedTransitions != null)
            {
                if (!_allowedTransitions.TryGetValue(from, out var set) || !set.Contains(to))
                    return false;
            }
            if (_guards != null && _guards.TryGetValue((from, to), out var guard))
                return guard();
            return true;
        }

        // ── Hot path ──────────────────────────────────────────────────────────────────

        /// <summary>
        /// Calls <see cref="IStateCore{TState}.Tick"/> on the current state.
        /// Skipped while <see cref="IsTransitioning"/> is <c>true</c>.
        /// This method performs no allocations and no dictionary lookups.
        /// Call it from <c>MonoBehaviour.Update</c> or attach a <see cref="StateMachineRunner"/>.
        /// </summary>
        public void Tick()
        {
            if (IsTransitioning || _currentStateObj == null) return;
            _currentStateObj.Tick();
        }

        // ── Protected helpers ─────────────────────────────────────────────────────────

        /// <summary>Resolves a registered state by key, throwing if not found.</summary>
        /// <exception cref="KeyNotFoundException">Thrown when <paramref name="key"/> is not registered.</exception>
        protected TStateObj Resolve(TState key)
        {
            if (_states.TryGetValue(key, out var state)) return state;
            throw new KeyNotFoundException($"State '{key}' is not registered in this machine.");
        }

        /// <summary>Attempts to resolve a registered state by key without throwing.</summary>
        protected bool TryGetState(TState key, out TStateObj state) =>
            _states.TryGetValue(key, out state);

        /// <summary>Returns the fallback state object, or <c>null</c> if no fallback is set.</summary>
        protected TStateObj GetFallbackObj()
        {
            if (!FallbackKey.HasValue) return null;
            _states.TryGetValue(FallbackKey.Value, out var fb);
            return fb;
        }

        /// <summary>Disposes all registered states that implement <see cref="IDisposable"/>.</summary>
        protected void DisposeRegisteredStates()
        {
            foreach (var state in _states.Values)
            {
                if (state is IDisposable d) d.Dispose();
            }
        }

        /// <summary>Emits a log message when <see cref="EnableLogging"/> is <c>true</c>.</summary>
        protected void Log(string message)
        {
            if (!EnableLogging) return;
            if (LogHandler != null) LogHandler(message);
            else Debug.Log($"[StateMachine<{typeof(TState).Name}>] {message}");
        }

        /// <summary>Raises <see cref="OnStateEntered"/>.</summary>
        protected void RaiseStateEntered(TState state) => OnStateEntered?.Invoke(state);

        /// <summary>Raises <see cref="OnStateExited"/>.</summary>
        protected void RaiseStateExited(TState state) => OnStateExited?.Invoke(state);

        /// <summary>Raises <see cref="OnStateChanged"/>.</summary>
        protected void RaiseStateChanged(TState from, TState to) => OnStateChanged?.Invoke(from, to);
    }
}
