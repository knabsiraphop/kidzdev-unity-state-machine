using System;

namespace KidzDev.Unity.StateMachine
{
    /// <summary>
    /// Synchronous state contract used by <see cref="StateMachine{TState}"/>.
    /// Implement this interface for states that perform instant, frame-synchronous setup and teardown.
    /// For animated or async transitions use <see cref="IAsyncState{TState}"/> instead.
    /// </summary>
    /// <typeparam name="TState">Enum identifying the state.</typeparam>
    public interface IState<TState> : IStateCore<TState> where TState : struct, Enum
    {
        /// <summary>Called once when the machine transitions into this state, before the previous state's exit fires events.</summary>
        void Enter();

        /// <summary>Called once when the machine transitions away from this state.</summary>
        void Exit();
    }
}
