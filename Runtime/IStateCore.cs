using System;

namespace KidzDev.Unity.StateMachine
{
    /// <summary>
    /// Shared base for both sync and async state objects. Provides the state key and the per-frame
    /// tick hook. <see cref="StateMachineBase{TState,TStateObj}"/> uses this to call <see cref="Tick"/>
    /// without knowing whether the concrete state is sync or async.
    /// </summary>
    /// <typeparam name="TState">Enum identifying the state.</typeparam>
    public interface IStateCore<TState> where TState : struct, Enum
    {
        /// <summary>The enum value that uniquely identifies this state.</summary>
        TState Key { get; }

        /// <summary>
        /// Called every frame while this state is active and the machine is not transitioning.
        /// Pump via <see cref="StateMachineBase{TState,TStateObj}.Tick"/> or
        /// attach a <see cref="StateMachineRunner"/> to a GameObject.
        /// </summary>
        void Tick();
    }
}
