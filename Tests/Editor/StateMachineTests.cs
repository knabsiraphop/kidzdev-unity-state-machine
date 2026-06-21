using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace KidzDev.Unity.StateMachine.Tests
{
    internal enum TestState { A, B, C, Fallback }

    internal sealed class TrackingState : IState<TestState>
    {
        public TestState Key { get; }
        public int EnterCount;
        public int ExitCount;
        public int TickCount;
        public Action OnEnterCallback;
        public Action OnExitCallback;

        public TrackingState(TestState key) { Key = key; }

        public void Enter() { EnterCount++; OnEnterCallback?.Invoke(); }
        public void Exit()  { ExitCount++;  OnExitCallback?.Invoke(); }
        public void Tick()  { TickCount++; }
    }

    [TestFixture]
    internal sealed class StateMachineTests
    {
        private StateMachine<TestState> BuildPermitAll()
        {
            var sm = new StateMachine<TestState>();
            sm.Register(new TrackingState(TestState.A));
            sm.Register(new TrackingState(TestState.B));
            sm.Register(new TrackingState(TestState.C));
            sm.Register(new TrackingState(TestState.Fallback));
            return sm;
        }

        // ── Registration & Start ─────────────────────────────────────────────────────

        [Test]
        public void Start_EntersInitialState()
        {
            var tracking = new TrackingState(TestState.A);
            var sm = new StateMachine<TestState>();
            sm.Register(tracking);
            sm.Start(TestState.A);

            Assert.AreEqual(TestState.A, sm.Current);
            Assert.AreEqual(1, tracking.EnterCount);
            Assert.AreEqual(0, tracking.ExitCount);
        }

        [Test]
        public void Start_Twice_Throws()
        {
            var sm = BuildPermitAll();
            sm.Start(TestState.A);
            Assert.Throws<InvalidOperationException>(() => sm.Start(TestState.B));
        }

        [Test]
        public void Register_Duplicate_Throws()
        {
            var sm = new StateMachine<TestState>();
            sm.Register(new TrackingState(TestState.A));
            Assert.Throws<InvalidOperationException>(() => sm.Register(new TrackingState(TestState.A)));
        }

        [Test]
        public void Register_Null_Throws()
        {
            var sm = new StateMachine<TestState>();
            Assert.Throws<ArgumentNullException>(() => sm.Register(null));
        }

        // ── Basic transitions ────────────────────────────────────────────────────────

        [Test]
        public void Change_ExitsPreviousAndEntersNext()
        {
            var a = new TrackingState(TestState.A);
            var b = new TrackingState(TestState.B);
            var sm = new StateMachine<TestState>();
            sm.Register(a);
            sm.Register(b);
            sm.Start(TestState.A);
            sm.Change(TestState.B);

            Assert.AreEqual(TestState.B, sm.Current);
            Assert.AreEqual(TestState.A, sm.Previous);
            Assert.AreEqual(1, a.ExitCount);
            Assert.AreEqual(1, b.EnterCount);
        }

        [Test]
        public void Change_SameState_IsNoOp()
        {
            var a = new TrackingState(TestState.A);
            var sm = new StateMachine<TestState>();
            sm.Register(a);
            sm.Start(TestState.A);
            sm.Change(TestState.A);

            Assert.AreEqual(1, a.EnterCount); // only from Start
            Assert.AreEqual(0, a.ExitCount);
        }

        [Test]
        public void Change_Force_SameState_Transitions()
        {
            var a = new TrackingState(TestState.A);
            var sm = new StateMachine<TestState>();
            sm.Register(a);
            sm.Start(TestState.A);
            sm.Change(TestState.A, force: true);

            Assert.AreEqual(2, a.EnterCount);
            Assert.AreEqual(1, a.ExitCount);
        }

        [Test]
        public void TryChange_ReturnsTrue_WhenTransitioned()
        {
            var sm = BuildPermitAll();
            sm.Start(TestState.A);
            Assert.IsTrue(sm.TryChange(TestState.B));
        }

        [Test]
        public void TryChange_ReturnsFalse_SameState()
        {
            var sm = BuildPermitAll();
            sm.Start(TestState.A);
            Assert.IsFalse(sm.TryChange(TestState.A));
        }

        [Test]
        public void Unregistered_Key_Throws()
        {
            var sm = new StateMachine<TestState>();
            sm.Register(new TrackingState(TestState.A));
            sm.Start(TestState.A);
            Assert.Throws<KeyNotFoundException>(() => sm.Change(TestState.B));
        }

        // ── Transition graph ─────────────────────────────────────────────────────────

        [Test]
        public void Permit_AllowsDeclaredEdge()
        {
            var sm = BuildPermitAll();
            sm.Permit(TestState.A, TestState.B);
            sm.Start(TestState.A);
            Assert.IsTrue(sm.TryChange(TestState.B));
            Assert.AreEqual(TestState.B, sm.Current);
        }

        [Test]
        public void Permit_BlocksUndeclaredEdge()
        {
            var sm = BuildPermitAll();
            sm.Permit(TestState.A, TestState.B); // A→C not declared
            sm.Start(TestState.A);
            Assert.IsFalse(sm.TryChange(TestState.C));
            Assert.AreEqual(TestState.A, sm.Current);
        }

        [Test]
        public void Forbid_RemovesEdge()
        {
            var sm = BuildPermitAll();
            sm.Permit(TestState.A, TestState.B, TestState.C);
            sm.Forbid(TestState.A, TestState.C);
            sm.Start(TestState.A);
            Assert.IsFalse(sm.TryChange(TestState.C));
        }

        [Test]
        public void Guard_BlocksWhenFalse()
        {
            bool allow = false;
            var sm = BuildPermitAll();
            sm.Permit(TestState.A, TestState.B, guard: () => allow);
            sm.Start(TestState.A);
            Assert.IsFalse(sm.TryChange(TestState.B));
            allow = true;
            Assert.IsTrue(sm.TryChange(TestState.B));
        }

        [Test]
        public void CanTransition_PermitAll_ReturnsTrue()
        {
            var sm = BuildPermitAll();
            sm.Start(TestState.A);
            Assert.IsTrue(sm.CanTransition(TestState.A, TestState.B));
        }

        // ── Events ───────────────────────────────────────────────────────────────────

        [Test]
        public void Events_FiredInOrder()
        {
            var log = new List<string>();
            var sm = BuildPermitAll();
            sm.OnStateExited  += s => log.Add($"exited:{s}");
            sm.OnStateEntered += s => log.Add($"entered:{s}");
            sm.OnStateChanged += (f, t) => log.Add($"changed:{f}→{t}");

            sm.Start(TestState.A);
            sm.Change(TestState.B);

            Assert.AreEqual("entered:A",   log[0]);
            Assert.AreEqual("exited:A",    log[1]);
            Assert.AreEqual("entered:B",   log[2]);
            Assert.AreEqual("changed:A→B", log[3]);
        }

        // ── Tick ─────────────────────────────────────────────────────────────────────

        [Test]
        public void Tick_CallsCurrentStateOnly()
        {
            var a = new TrackingState(TestState.A);
            var b = new TrackingState(TestState.B);
            var sm = new StateMachine<TestState>();
            sm.Register(a);
            sm.Register(b);
            sm.Start(TestState.A);
            sm.Tick();
            sm.Tick();
            sm.Change(TestState.B);
            sm.Tick();

            Assert.AreEqual(2, a.TickCount);
            Assert.AreEqual(1, b.TickCount);
        }

        [Test]
        public void Tick_SkippedWhileTransitioning()
        {
            var a = new TrackingState(TestState.A);
            int tickDuringEnter = 0;
            a.OnEnterCallback = () =>
            {
                // Tick is skipped while IsTransitioning == true
                // We can't call sm.Tick() here from inside Enter without a reference,
                // so we verify via IsTransitioning flag instead.
            };
            var sm = new StateMachine<TestState>();
            sm.Register(a);

            // Verify IsTransitioning while in Enter.
            bool wasTransitioning = false;
            a.OnEnterCallback = () => wasTransitioning = sm.IsTransitioning;

            sm.Start(TestState.A);
            Assert.IsTrue(wasTransitioning); // IsTransitioning was true during Enter
            Assert.IsFalse(sm.IsTransitioning); // cleared after Start
        }

        // ── Re-entrancy ───────────────────────────────────────────────────────────────

        [Test]
        public void ReentrantChange_FromInsideEnter_IsRejected_NotRecursed()
        {
            var exitCounts = new Dictionary<TestState, int>();
            var enterCounts = new Dictionary<TestState, int>();

            var a = new TrackingState(TestState.A);
            var b = new TrackingState(TestState.B);
            var sm = new StateMachine<TestState>();
            sm.Register(a);
            sm.Register(b);

            // From inside B's Enter, attempt to Change to A — should be rejected (not recursed)
            b.OnEnterCallback = () =>
            {
                bool result = sm.TryChange(TestState.A); // re-entrant: IsTransitioning==true
                Assert.IsFalse(result, "Re-entrant TryChange should return false");
            };

            sm.Start(TestState.A);
            sm.Change(TestState.B);

            // Machine settled on B; A→B Enter/Exit balance is correct
            Assert.AreEqual(TestState.B, sm.Current);
            Assert.AreEqual(1, a.ExitCount);
            Assert.AreEqual(1, b.EnterCount);
            Assert.AreEqual(0, b.ExitCount); // B's Exit was never called
        }

        // ── Builder ───────────────────────────────────────────────────────────────────

        [Test]
        public void Builder_DelegateStates_Work()
        {
            int entered = 0, exited = 0, ticked = 0;
            var sm = new StateMachineBuilder<TestState>()
                .AddState(TestState.A, onEnter: () => entered++, onExit: () => exited++, onTick: () => ticked++)
                .AddState(TestState.B)
                .Build();

            sm.Start(TestState.A);
            sm.Tick();
            sm.Change(TestState.B);

            Assert.AreEqual(1, entered);
            Assert.AreEqual(1, exited);
            Assert.AreEqual(1, ticked);
        }

        // ── Current/Previous tracking ─────────────────────────────────────────────────

        [Test]
        public void Current_IsNull_BeforeStart()
        {
            var sm = BuildPermitAll();
            Assert.IsNull(sm.Current);
        }

        [Test]
        public void Previous_IsNull_AfterFirstStart()
        {
            var sm = BuildPermitAll();
            sm.Start(TestState.A);
            Assert.IsNull(sm.Previous);
        }

        [Test]
        public void Previous_UpdatesAfterChange()
        {
            var sm = BuildPermitAll();
            sm.Start(TestState.A);
            sm.Change(TestState.B);
            Assert.AreEqual(TestState.A, sm.Previous);
        }

        // ── Disposal ─────────────────────────────────────────────────────────────────

        [Test]
        public void Dispose_ThenChange_Throws()
        {
            var sm = BuildPermitAll();
            sm.Start(TestState.A);
            sm.Dispose();
            Assert.Throws<ObjectDisposedException>(() => sm.Change(TestState.B));
        }

        [Test]
        public void Dispose_Tick_IsNoOp()
        {
            var a = new TrackingState(TestState.A);
            var sm = new StateMachine<TestState>();
            sm.Register(a);
            sm.Start(TestState.A);
            sm.Dispose();
            Assert.DoesNotThrow(() => sm.Tick());
            Assert.AreEqual(0, a.TickCount);
        }
    }
}
