using System;

namespace KidzDev.Unity.StateMachine
{
    /// <summary>
    /// Closure-based implementation of <see cref="IState{TState}"/>.
    /// Use this (or the builder's delegate overloads) when a dedicated class would be overkill.
    /// </summary>
    /// <typeparam name="TState">Enum identifying the state.</typeparam>
    public sealed class DelegateState<TState> : IState<TState> where TState : struct, Enum
    {
        private readonly Action _onEnter;
        private readonly Action _onExit;
        private readonly Action _onTick;

        /// <inheritdoc/>
        public TState Key { get; }

        /// <summary>
        /// Creates a delegate-backed sync state.
        /// </summary>
        /// <param name="key">The enum value identifying this state.</param>
        /// <param name="onEnter">Optional delegate called on <see cref="Enter"/>.</param>
        /// <param name="onExit">Optional delegate called on <see cref="Exit"/>.</param>
        /// <param name="onTick">Optional delegate called on <see cref="Tick"/>.</param>
        public DelegateState(TState key, Action onEnter = null, Action onExit = null, Action onTick = null)
        {
            Key = key;
            _onEnter = onEnter;
            _onExit = onExit;
            _onTick = onTick;
        }

        /// <inheritdoc/>
        public void Enter() => _onEnter?.Invoke();

        /// <inheritdoc/>
        public void Exit() => _onExit?.Invoke();

        /// <inheritdoc/>
        public void Tick() => _onTick?.Invoke();
    }
}
