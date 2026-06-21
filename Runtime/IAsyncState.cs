using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace KidzDev.Unity.StateMachine
{
    /// <summary>
    /// Async state contract used by <see cref="AsyncStateMachine{TState}"/>.
    /// Implement this interface for states that perform animated or otherwise asynchronous entry and exit.
    /// The supplied <see cref="CancellationToken"/> is linked to both the caller token and the machine's
    /// lifetime token, so awaiting it is safe with respect to disposal.
    /// </summary>
    /// <typeparam name="TState">Enum identifying the state.</typeparam>
    public interface IAsyncState<TState> : IStateCore<TState> where TState : struct, Enum
    {
        /// <summary>
        /// Called once when the machine transitions into this state.
        /// Await animations, resource loads, or any async setup here.
        /// </summary>
        /// <param name="ct">Combined caller + machine-lifetime cancellation token.</param>
        UniTask EnterAsync(CancellationToken ct);

        /// <summary>
        /// Called once when the machine transitions away from this state.
        /// Await teardown animations or cleanup here.
        /// If this throws, the machine stays on the current state and the exception propagates.
        /// </summary>
        /// <param name="ct">Combined caller + machine-lifetime cancellation token.</param>
        UniTask ExitAsync(CancellationToken ct);
    }
}
