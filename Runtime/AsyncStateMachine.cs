using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace KidzDev.Unity.StateMachine
{
    /// <summary>
    /// UniTask-async state machine. Enter and Exit are awaited, enabling animations, resource loads,
    /// or any other async work to complete before the transition settles.
    /// </summary>
    /// <typeparam name="TState">Enum identifying states.</typeparam>
    /// <remarks>
    /// <b>No-state-collapse guarantees:</b>
    /// <list type="bullet">
    ///   <item><c>Current</c> is never <c>null</c> after a successful <see cref="StartAsync"/>.</item>
    ///   <item>Exit(old) is always awaited before Enter(new) is called; both run inside one <c>try/finally</c>.</item>
    ///   <item>If ExitAsync throws, the machine stays on the current state and the exception propagates.</item>
    ///   <item>If EnterAsync throws, the machine attempts one fallback hop (if a fallback is set). If the
    ///         fallback's Enter also fails, the original exception propagates and the machine stays on the
    ///         previous resting state.</item>
    ///   <item>Re-entrant <see cref="ChangeAsync"/> calls are never recursed; they queue into a single
    ///         pending slot and are drained iteratively by the in-flight call.</item>
    ///   <item><see cref="Dispose"/> cancels in-flight work via a linked <see cref="CancellationTokenSource"/>.</item>
    /// </list>
    /// <b>Thread safety:</b> main-thread only; not guarded for concurrent OS-thread access.
    /// </remarks>
    public sealed class AsyncStateMachine<TState> : StateMachineBase<TState, IAsyncState<TState>>, IDisposable
        where TState : struct, Enum
    {
        private readonly CancellationTokenSource _lifetimeCts = new CancellationTokenSource();
        private bool _disposed;

        // Single pending-target slot for QueueLatest. Overwrites on every new request; older
        // intermediates are dropped intentionally (latest wins).
        private TState? _pendingTarget;

        /// <summary>The policy that governs what happens when <see cref="ChangeAsync"/> is called while a transition is in flight.</summary>
        public TransitionPolicy Policy { get; }

        /// <summary>
        /// Creates an async state machine.
        /// </summary>
        /// <param name="policy">
        /// <see cref="TransitionPolicy.Reject"/> (default) — overlapping requests are discarded and logged.<br/>
        /// <see cref="TransitionPolicy.QueueLatest"/> — the most recent request is remembered and applied
        /// after the current transition settles (latest wins).
        /// </param>
        public AsyncStateMachine(TransitionPolicy policy = TransitionPolicy.Reject)
        {
            Policy = policy;
        }

        // ── Lifecycle ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Enters the machine into <paramref name="initialState"/> (or the fallback if omitted).
        /// Must be called exactly once before <see cref="ChangeAsync"/>.
        /// </summary>
        /// <param name="initialState">
        /// Starting state key. When <c>null</c> the fallback state (if set) is used.
        /// </param>
        /// <param name="ct">Optional external cancellation token linked to the machine's lifetime token.</param>
        /// <exception cref="InvalidOperationException">
        /// Thrown if already started, if transitioning, or if no initial/fallback state is available.
        /// </exception>
        /// <exception cref="KeyNotFoundException">Thrown if the resolved key is not registered.</exception>
        public async UniTask StartAsync(TState? initialState = null, CancellationToken ct = default)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(AsyncStateMachine<TState>));
            if (IsTransitioning) throw new InvalidOperationException("Cannot start: already transitioning.");
            if (Current.HasValue) throw new InvalidOperationException("Already started. Use ChangeAsync to switch state.");

            var key = initialState
                ?? FallbackKey
                ?? throw new InvalidOperationException(
                    "StartAsync: no initialState provided and no fallback state is set.");

            var stateObj = Resolve(key);

            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _lifetimeCts.Token);
            IsTransitioning = true;
            Current = key;
            _currentStateObj = stateObj;
            try
            {
                await stateObj.EnterAsync(linked.Token);
                RaiseStateEntered(key);
            }
            catch
            {
                Current = null;
                _currentStateObj = null;
                _pendingTarget = null;
                throw;
            }
            finally
            {
                IsTransitioning = false;
            }

            // Drain a QueueLatest request that arrived during EnterAsync (ChangeAsync sets
            // _pendingTarget while IsTransitioning is true; StartAsync must consume it here).
            if (Policy == TransitionPolicy.QueueLatest && _pendingTarget.HasValue)
            {
                var pending = _pendingTarget.Value;
                _pendingTarget = null;
                await ChangeAsync(pending, ct: ct);
            }
        }

        // ── Transitions ───────────────────────────────────────────────────────────────

        /// <summary>
        /// Transitions to <paramref name="next"/>, awaiting ExitAsync and EnterAsync in sequence.
        /// </summary>
        /// <param name="next">Target state key.</param>
        /// <param name="force">When <c>true</c>, bypasses same-state and graph/guard checks.</param>
        /// <param name="ct">
        /// Optional caller cancellation token. It is linked with the machine's lifetime token so
        /// either side can cancel in-flight work.
        /// </param>
        /// <remarks>
        /// When <see cref="Policy"/> is <see cref="TransitionPolicy.QueueLatest"/> and a transition is
        /// already running, this call records <paramref name="next"/> as the pending target and returns
        /// immediately. The in-flight call drains the pending slot once it settles.<br/>
        /// <b>Cancellation contract:</b> if cancelled during ExitAsync the machine stays on the current
        /// state and the <see cref="OperationCanceledException"/> propagates. If cancelled after the
        /// commit point (during EnterAsync) the machine has already moved to the target state; the
        /// exception still propagates and the caller must re-drive from that target.
        /// </remarks>
        public async UniTask ChangeAsync(TState next, bool force = false, CancellationToken ct = default)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(AsyncStateMachine<TState>));

            if (!force && Current.HasValue && EqualityComparer<TState>.Default.Equals(Current.Value, next))
                return;

            if (IsTransitioning)
            {
                if (Policy == TransitionPolicy.QueueLatest)
                {
                    _pendingTarget = next;
                }
                else
                {
                    Log($"ChangeAsync rejected (Reject policy): transitioning in flight. Requested: {next}");
                }
                return;
            }

            if (!force && Current.HasValue && !CanTransition(Current.Value, next))
            {
                Log($"Transition blocked: {Current.Value} → {next} is not permitted.");
                return;
            }

            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _lifetimeCts.Token);

            // Take the guard once for the entire drain loop. Re-entrant calls during the loop
            // will queue into _pendingTarget and be picked up iteratively, never recursed.
            IsTransitioning = true;

            // isFallbackAttempt prevents infinite recovery: only one fallback hop is allowed.
            bool isFallbackAttempt = false;
            TState? targetKey = next;

            try
            {
                while (targetKey.HasValue)
                {
                    var target = targetKey.Value;
                    targetKey = null;

                    var nextObj = Resolve(target);
                    TState? from = Current;

                    // ── Exit current state ──────────────────────────────────────────
                    if (_currentStateObj != null && Current.HasValue)
                    {
                        try
                        {
                            await _currentStateObj.ExitAsync(linked.Token);
                            RaiseStateExited(Current.Value);
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex)
                        {
                            // Exit failure: stay on current state, surface the exception.
                            Log($"ExitAsync failed for '{Current.Value}': {ex.Message}. Staying on current state.");
                            throw;
                        }
                    }

                    // ── Commit (point of no return for this hop) ────────────────────
                    Previous = Current;
                    Current = target;
                    _currentStateObj = nextObj;

                    // ── Enter new state ─────────────────────────────────────────────
                    try
                    {
                        await nextObj.EnterAsync(linked.Token);
                        RaiseStateEntered(target);
                        if (from.HasValue) RaiseStateChanged(from.Value, target);
                        isFallbackAttempt = false; // successful hop resets the flag
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        // Enter failure: attempt one fallback hop, then surface the exception.
                        if (!isFallbackAttempt
                            && FallbackKey.HasValue
                            && !EqualityComparer<TState>.Default.Equals(FallbackKey.Value, target))
                        {
                            Log($"EnterAsync failed for '{target}': {ex.Message}. Attempting fallback '{FallbackKey.Value}'.");
                            isFallbackAttempt = true;
                            targetKey = FallbackKey.Value;
                            // Loop continues: will Exit the failed state, then Enter fallback.
                            continue;
                        }

                        Log($"EnterAsync failed for '{target}'{(isFallbackAttempt ? " (fallback)" : "")}. Machine faulted: {ex.Message}");
                        throw;
                    }

                    // ── Drain QueueLatest pending slot ──────────────────────────────
                    if (Policy == TransitionPolicy.QueueLatest && _pendingTarget.HasValue)
                    {
                        var pending = _pendingTarget.Value;
                        _pendingTarget = null;
                        isFallbackAttempt = false;

                        if (Current.HasValue && EqualityComparer<TState>.Default.Equals(Current.Value, pending))
                            break;

                        if (Current.HasValue && !CanTransition(Current.Value, pending))
                        {
                            Log($"Pending transition blocked: {Current.Value} → {pending} is not permitted.");
                            break;
                        }

                        targetKey = pending;
                        continue;
                    }

                    break;
                }
            }
            finally
            {
                IsTransitioning = false;
            }
        }

        // ── IDisposable ───────────────────────────────────────────────────────────────

        /// <summary>
        /// Cancels any in-flight transition and disposes all registered states that implement
        /// <see cref="IDisposable"/>. Safe to call from <c>OnDestroy</c>.
        /// </summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _currentStateObj = null;
            _lifetimeCts.Cancel();
            _lifetimeCts.Dispose();
            DisposeRegisteredStates();
        }
    }
}
