using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace KidzDev.Unity.StateMachine
{
    /// <summary>
    /// Closure-based implementation of <see cref="IAsyncState{TState}"/>.
    /// Use this (or the builder's delegate overloads) when a dedicated class would be overkill.
    /// </summary>
    /// <typeparam name="TState">Enum identifying the state.</typeparam>
    public sealed class DelegateAsyncState<TState> : IAsyncState<TState> where TState : struct, Enum
    {
        private readonly Func<CancellationToken, UniTask> _onEnter;
        private readonly Func<CancellationToken, UniTask> _onExit;
        private readonly Action _onTick;

        /// <inheritdoc/>
        public TState Key { get; }

        /// <summary>
        /// Creates a delegate-backed async state.
        /// </summary>
        /// <param name="key">The enum value identifying this state.</param>
        /// <param name="onEnter">Optional async delegate called on <see cref="EnterAsync"/>.</param>
        /// <param name="onExit">Optional async delegate called on <see cref="ExitAsync"/>.</param>
        /// <param name="onTick">Optional delegate called on <see cref="Tick"/>.</param>
        public DelegateAsyncState(
            TState key,
            Func<CancellationToken, UniTask> onEnter = null,
            Func<CancellationToken, UniTask> onExit = null,
            Action onTick = null)
        {
            Key = key;
            _onEnter = onEnter;
            _onExit = onExit;
            _onTick = onTick;
        }

        /// <inheritdoc/>
        public UniTask EnterAsync(CancellationToken ct) =>
            _onEnter != null ? _onEnter(ct) : UniTask.CompletedTask;

        /// <inheritdoc/>
        public UniTask ExitAsync(CancellationToken ct) =>
            _onExit != null ? _onExit(ct) : UniTask.CompletedTask;

        /// <inheritdoc/>
        public void Tick() => _onTick?.Invoke();
    }
}
