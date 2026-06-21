using System;
using System.Collections.Generic;

namespace KidzDev.Unity.StateMachine
{
    /// <summary>
    /// Synchronous state machine. All Enter/Exit callbacks run synchronously and return before
    /// <see cref="Change"/> returns to the caller.
    /// </summary>
    /// <typeparam name="TState">Enum identifying states.</typeparam>
    /// <remarks>
    /// <b>Re-entrancy:</b> a <see cref="Change"/> call made from inside an <c>Enter</c> or <c>Exit</c>
    /// callback is detected via <see cref="StateMachineBase{TState,TStateObj}.IsTransitioning"/> and
    /// logged + rejected (never recursed). There is no stack risk.
    /// <br/>
    /// <b>Thread safety:</b> main-thread only; not guarded for concurrent OS-thread access.
    /// </remarks>
    public sealed class StateMachine<TState> : StateMachineBase<TState, IState<TState>>, IDisposable
        where TState : struct, Enum
    {
        private bool _disposed;

        // ── Lifecycle ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Enters <paramref name="initialState"/> and fires its <c>Enter</c> callback.
        /// Must be called exactly once before <see cref="Change"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">Thrown if the machine is already started or transitioning.</exception>
        /// <exception cref="KeyNotFoundException">Thrown if <paramref name="initialState"/> is not registered.</exception>
        public void Start(TState initialState)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(StateMachine<TState>));
            if (IsTransitioning) throw new InvalidOperationException("Cannot start: already transitioning.");
            if (Current.HasValue) throw new InvalidOperationException("Already started. Use Change to switch state.");

            var stateObj = Resolve(initialState);

            IsTransitioning = true;
            try
            {
                Current = initialState;
                _currentStateObj = stateObj;
                stateObj.Enter();
                RaiseStateEntered(initialState);
            }
            catch
            {
                Current = null;
                _currentStateObj = null;
                throw;
            }
            finally
            {
                IsTransitioning = false;
            }
        }

        // ── Transitions ───────────────────────────────────────────────────────────────

        /// <summary>
        /// Transitions to <paramref name="next"/>. Blocked transitions (same-state, graph/guard) are
        /// logged and silently ignored. Unexpected exceptions from <c>Enter</c>/<c>Exit</c> propagate;
        /// <see cref="StateMachineBase{TState,TStateObj}.IsTransitioning"/> is always cleared via
        /// <c>try/finally</c> so the machine remains operable.
        /// </summary>
        /// <param name="next">Target state key.</param>
        /// <param name="force">When <c>true</c>, bypasses same-state and graph/guard checks.</param>
        /// <exception cref="KeyNotFoundException">Thrown if <paramref name="next"/> is not registered.</exception>
        public void Change(TState next, bool force = false) => TryChange(next, force);

        /// <summary>
        /// Attempts to transition to <paramref name="next"/>.
        /// </summary>
        /// <returns>
        /// <c>true</c> if the transition occurred; <c>false</c> if it was blocked by a guard, the
        /// transition graph, same-state deduplication, or a re-entrant call.
        /// </returns>
        /// <exception cref="KeyNotFoundException">Thrown if <paramref name="next"/> is not registered.</exception>
        public bool TryChange(TState next, bool force = false)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(StateMachine<TState>));

            if (IsTransitioning)
            {
                Log($"Change rejected: already transitioning. Requested: {next}");
                return false;
            }

            if (!force && Current.HasValue && EqualityComparer<TState>.Default.Equals(Current.Value, next))
                return false;

            if (!force && Current.HasValue && !CanTransition(Current.Value, next))
            {
                Log($"Transition blocked: {Current.Value} → {next} is not permitted.");
                return false;
            }

            var nextObj = Resolve(next);

            IsTransitioning = true;
            TState? from = Current;
            try
            {
                if (_currentStateObj != null && Current.HasValue)
                {
                    _currentStateObj.Exit();
                    RaiseStateExited(Current.Value);
                }

                Previous = Current;
                Current = next;
                _currentStateObj = nextObj;

                nextObj.Enter();
                RaiseStateEntered(next);
                if (from.HasValue) RaiseStateChanged(from.Value, next);
            }
            finally
            {
                IsTransitioning = false;
            }

            return true;
        }

        // ── IDisposable ───────────────────────────────────────────────────────────────

        /// <summary>
        /// Disposes all registered states that implement <see cref="IDisposable"/>.
        /// Safe to call from <c>OnDestroy</c>.
        /// </summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _currentStateObj = null;
            DisposeRegisteredStates();
        }
    }
}
