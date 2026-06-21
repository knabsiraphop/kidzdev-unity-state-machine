using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace KidzDev.Unity.StateMachine.Tests
{
    internal enum AsyncTestState { A, B, C, Fallback }

    internal sealed class AsyncTrackingState : IAsyncState<AsyncTestState>
    {
        public AsyncTestState Key { get; }
        public int EnterCount;
        public int ExitCount;
        public int TickCount;
        public Func<CancellationToken, UniTask> OnEnterOverride;
        public Func<CancellationToken, UniTask> OnExitOverride;

        public AsyncTrackingState(AsyncTestState key) { Key = key; }

        public async UniTask EnterAsync(CancellationToken ct)
        {
            EnterCount++;
            if (OnEnterOverride != null) await OnEnterOverride(ct);
        }

        public async UniTask ExitAsync(CancellationToken ct)
        {
            ExitCount++;
            if (OnExitOverride != null) await OnExitOverride(ct);
        }

        public void Tick() { TickCount++; }
    }

    [TestFixture]
    internal sealed class AsyncStateMachineTests
    {
        private (AsyncStateMachine<AsyncTestState> sm,
                 Dictionary<AsyncTestState, AsyncTrackingState> states) BuildMachine(
            TransitionPolicy policy = TransitionPolicy.Reject)
        {
            var states = new Dictionary<AsyncTestState, AsyncTrackingState>
            {
                [AsyncTestState.A]        = new AsyncTrackingState(AsyncTestState.A),
                [AsyncTestState.B]        = new AsyncTrackingState(AsyncTestState.B),
                [AsyncTestState.C]        = new AsyncTrackingState(AsyncTestState.C),
                [AsyncTestState.Fallback] = new AsyncTrackingState(AsyncTestState.Fallback),
            };
            var sm = new AsyncStateMachine<AsyncTestState>(policy);
            foreach (var s in states.Values) sm.Register(s);
            sm.SetFallback(AsyncTestState.Fallback);
            return (sm, states);
        }

        // ── Ordering ──────────────────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator ChangeAsync_ExitBeforeEnter() => UniTask.ToCoroutine(async () =>
        {
            var log = new List<string>();
            var (sm, states) = BuildMachine();
            states[AsyncTestState.A].OnExitOverride  = _ => { log.Add("exitA"); return UniTask.CompletedTask; };
            states[AsyncTestState.B].OnEnterOverride = _ => { log.Add("enterB"); return UniTask.CompletedTask; };

            await sm.StartAsync(AsyncTestState.A);
            await sm.ChangeAsync(AsyncTestState.B);

            Assert.AreEqual("exitA",  log[0]);
            Assert.AreEqual("enterB", log[1]);
        });

        // ── Reentrancy (Reject) ───────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator RejectPolicy_OverlappingCall_IsDiscarded() => UniTask.ToCoroutine(async () =>
        {
            var (sm, states) = BuildMachine(TransitionPolicy.Reject);

            // A's exit takes a frame so the second call arrives mid-flight
            var tcs = new UniTaskCompletionSource();
            states[AsyncTestState.A].OnExitOverride = async _ => await tcs.Task;

            await sm.StartAsync(AsyncTestState.A);

            var firstChange  = sm.ChangeAsync(AsyncTestState.B);
            var secondChange = sm.ChangeAsync(AsyncTestState.C); // arrives while first is in ExitAsync

            tcs.TrySetResult();
            await UniTask.WhenAll(firstChange, secondChange);

            // C was rejected; machine settled on B
            Assert.AreEqual(AsyncTestState.B, sm.Current);
            Assert.AreEqual(0, states[AsyncTestState.C].EnterCount);
        });

        // ── QueueLatest ───────────────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator QueueLatest_LastRequestWins() => UniTask.ToCoroutine(async () =>
        {
            var (sm, states) = BuildMachine(TransitionPolicy.QueueLatest);

            var tcs = new UniTaskCompletionSource();
            states[AsyncTestState.A].OnExitOverride = async _ => await tcs.Task;

            await sm.StartAsync(AsyncTestState.A);

            var t1 = sm.ChangeAsync(AsyncTestState.B); // starts transition A→B, blocks in ExitA
            sm.ChangeAsync(AsyncTestState.C).Forget(); // arrives mid-flight: queued as pending
            sm.ChangeAsync(AsyncTestState.B).Forget(); // overwrites pending with B

            tcs.TrySetResult(); // unblock ExitA
            await t1;

            // Pending was B (last win); machine should have transitioned to B, not C
            await UniTask.NextFrame(); // let drain loop finish
            Assert.AreEqual(AsyncTestState.B, sm.Current);
        });

        [UnityTest]
        public IEnumerator QueueLatest_DrainedIteratively_NotRecursed() => UniTask.ToCoroutine(async () =>
        {
            var (sm, states) = BuildMachine(TransitionPolicy.QueueLatest);

            var tcs = new UniTaskCompletionSource();
            states[AsyncTestState.A].OnExitOverride = async _ => await tcs.Task;

            await sm.StartAsync(AsyncTestState.A);

            var first = sm.ChangeAsync(AsyncTestState.B);
            sm.ChangeAsync(AsyncTestState.C).Forget(); // pending

            tcs.TrySetResult();
            await first;
            await UniTask.NextFrame();

            // B→C transition should have been drained; Enter counts must be exactly 1 each
            Assert.AreEqual(1, states[AsyncTestState.B].EnterCount);
            Assert.AreEqual(1, states[AsyncTestState.B].ExitCount); // B was exited during drain
            Assert.AreEqual(AsyncTestState.C, sm.Current);
        });

        // ── Exit failure ──────────────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator ExitThrows_MachineStaysOnCurrentState() => UniTask.ToCoroutine(async () =>
        {
            var (sm, states) = BuildMachine();
            states[AsyncTestState.A].OnExitOverride = _ => throw new Exception("Exit failed");

            await sm.StartAsync(AsyncTestState.A);

            try { await sm.ChangeAsync(AsyncTestState.B); }
            catch (Exception ex) when (ex.Message == "Exit failed") { }

            Assert.AreEqual(AsyncTestState.A, sm.Current);
            Assert.AreEqual(0, states[AsyncTestState.B].EnterCount);
            Assert.IsFalse(sm.IsTransitioning);
        });

        // ── Enter failure / fallback ──────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator EnterThrows_FallsBackToFallback() => UniTask.ToCoroutine(async () =>
        {
            var (sm, states) = BuildMachine();
            states[AsyncTestState.B].OnEnterOverride = _ => throw new Exception("Enter failed");

            await sm.StartAsync(AsyncTestState.A);

            try { await sm.ChangeAsync(AsyncTestState.B); }
            catch (Exception ex) when (ex.Message == "Enter failed") { }

            // Machine should now be on Fallback (one recovery hop)
            Assert.AreEqual(AsyncTestState.Fallback, sm.Current);
            Assert.IsFalse(sm.IsTransitioning);
        });

        [UnityTest]
        public IEnumerator FallbackEnterAlsoThrows_MachineFaultsWithoutInfiniteLoop() => UniTask.ToCoroutine(async () =>
        {
            var (sm, states) = BuildMachine();
            states[AsyncTestState.B].OnEnterOverride       = _ => throw new Exception("Enter B failed");
            states[AsyncTestState.Fallback].OnEnterOverride = _ => throw new Exception("Fallback failed");

            await sm.StartAsync(AsyncTestState.A);

            Exception caught = null;
            try { await sm.ChangeAsync(AsyncTestState.B); }
            catch (Exception ex) { caught = ex; }

            Assert.IsNotNull(caught);
            Assert.IsFalse(sm.IsTransitioning, "IsTransitioning must be cleared even on fallback failure");
            // Current may be Fallback (committed before its Enter failed) or A; either way not null
            Assert.IsTrue(sm.Current.HasValue, "Current must not be null");
        });

        // ── Cancellation ──────────────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator Cancellation_ClearsTransitionGuard() => UniTask.ToCoroutine(async () =>
        {
            var (sm, states) = BuildMachine();
            var cts = new CancellationTokenSource();

            var tcs = new UniTaskCompletionSource();
            states[AsyncTestState.A].OnExitOverride = async ct =>
            {
                cts.Cancel();
                await tcs.Task.AttachExternalCancellation(ct);
            };

            await sm.StartAsync(AsyncTestState.A);

            try { await sm.ChangeAsync(AsyncTestState.B, ct: cts.Token); }
            catch (OperationCanceledException) { }

            Assert.IsFalse(sm.IsTransitioning, "IsTransitioning must be cleared on cancellation");
        });

        // ── Null/no-collapse invariants ───────────────────────────────────────────────

        [UnityTest]
        public IEnumerator Current_NeverNull_AfterStart() => UniTask.ToCoroutine(async () =>
        {
            var (sm, states) = BuildMachine();
            await sm.StartAsync(AsyncTestState.A);
            Assert.IsTrue(sm.Current.HasValue);
        });

        [UnityTest]
        public IEnumerator Current_IsNull_BeforeStart() => UniTask.ToCoroutine(async () =>
        {
            var (sm, _) = BuildMachine();
            Assert.IsNull(sm.Current);
            await UniTask.CompletedTask;
        });

        // ── Disposal ─────────────────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator Dispose_CancelsInFlightTransition() => UniTask.ToCoroutine(async () =>
        {
            var (sm, states) = BuildMachine();
            var tcs = new UniTaskCompletionSource();
            states[AsyncTestState.A].OnExitOverride = async ct => await tcs.Task.AttachExternalCancellation(ct);

            await sm.StartAsync(AsyncTestState.A);

            var changeTask = sm.ChangeAsync(AsyncTestState.B);
            sm.Dispose(); // cancels _lifetimeCts → cancels ExitAsync
            tcs.TrySetResult();

            try { await changeTask; }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
        });

        [UnityTest]
        public IEnumerator Dispose_DisposesDisposableStates() => UniTask.ToCoroutine(async () =>
        {
            bool stateDisposed = false;
            var disposableState = new DisposableAsyncState(AsyncTestState.A, () => stateDisposed = true);
            var sm = new AsyncStateMachine<AsyncTestState>();
            sm.Register(disposableState);
            await sm.StartAsync(AsyncTestState.A);
            sm.Dispose();
            Assert.IsTrue(stateDisposed);
        });

        // ── StartAsync QueueLatest drain ──────────────────────────────────────────────

        [UnityTest]
        public IEnumerator StartAsync_QueueLatest_DrainsPendingAfterEnter() => UniTask.ToCoroutine(async () =>
        {
            var (sm, states) = BuildMachine(TransitionPolicy.QueueLatest);

            var tcs = new UniTaskCompletionSource();
            states[AsyncTestState.A].OnEnterOverride = async _ => await tcs.Task;

            // StartAsync is in-flight, blocked in A's EnterAsync
            var startTask = sm.StartAsync(AsyncTestState.A);

            // Queue B while StartAsync is mid-Enter (IsTransitioning == true)
            sm.ChangeAsync(AsyncTestState.B).Forget();

            tcs.TrySetResult();
            await startTask;

            // StartAsync must have drained _pendingTarget and transitioned to B
            await UniTask.NextFrame();
            Assert.AreEqual(AsyncTestState.B, sm.Current);
            Assert.AreEqual(1, states[AsyncTestState.A].EnterCount);
            Assert.AreEqual(1, states[AsyncTestState.A].ExitCount);
            Assert.AreEqual(1, states[AsyncTestState.B].EnterCount);
        });

        // ── Tick ─────────────────────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator Tick_CallsCurrentState() => UniTask.ToCoroutine(async () =>
        {
            var (sm, states) = BuildMachine();
            await sm.StartAsync(AsyncTestState.A);
            sm.Tick();
            sm.Tick();
            Assert.AreEqual(2, states[AsyncTestState.A].TickCount);
        });

        [UnityTest]
        public IEnumerator Dispose_Tick_IsNoOp() => UniTask.ToCoroutine(async () =>
        {
            var (sm, states) = BuildMachine();
            await sm.StartAsync(AsyncTestState.A);
            sm.Dispose();
            Assert.DoesNotThrow(() => sm.Tick());
            Assert.AreEqual(0, states[AsyncTestState.A].TickCount);
        });

        // ── Builder ───────────────────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator Builder_WiresCorrectly() => UniTask.ToCoroutine(async () =>
        {
            int entered = 0;
            var asm = new AsyncStateMachineBuilder<AsyncTestState>()
                .AddState(AsyncTestState.A, onEnter: _ => { entered++; return UniTask.CompletedTask; })
                .AddState(AsyncTestState.B)
                .WithPolicy(TransitionPolicy.QueueLatest)
                .EnableLogging()
                .Build();

            await asm.StartAsync(AsyncTestState.A);
            Assert.AreEqual(1, entered);
            Assert.AreEqual(TransitionPolicy.QueueLatest, asm.Policy);
        });

        // ── Helpers ───────────────────────────────────────────────────────────────────

        private sealed class DisposableAsyncState : IAsyncState<AsyncTestState>, IDisposable
        {
            private readonly Action _onDispose;
            public AsyncTestState Key { get; }
            public DisposableAsyncState(AsyncTestState key, Action onDispose) { Key = key; _onDispose = onDispose; }
            public UniTask EnterAsync(CancellationToken ct) => UniTask.CompletedTask;
            public UniTask ExitAsync(CancellationToken ct) => UniTask.CompletedTask;
            public void Tick() { }
            public void Dispose() => _onDispose?.Invoke();
        }
    }
}
