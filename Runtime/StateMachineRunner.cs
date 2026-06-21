using System;
using UnityEngine;

namespace KidzDev.Unity.StateMachine
{
    /// <summary>
    /// Optional <see cref="MonoBehaviour"/> that pumps a bound tick delegate every <c>Update</c>.
    /// Attach to any GameObject and call <see cref="Bind"/> to connect a machine's <c>Tick</c> method.
    /// </summary>
    /// <example>
    /// <code>
    /// var runner = gameObject.AddComponent&lt;StateMachineRunner&gt;();
    /// runner.Bind(stateMachine.Tick);
    ///
    /// // Or for an async machine:
    /// runner.Bind(asyncStateMachine.Tick);
    /// </code>
    /// </example>
    [AddComponentMenu("KidzDev/State Machine Runner")]
    public sealed class StateMachineRunner : MonoBehaviour
    {
        private Action _tick;

        /// <summary>
        /// Binds a tick delegate that will be called every <c>Update</c>.
        /// Pass <c>null</c> to unbind.
        /// </summary>
        public void Bind(Action tick) => _tick = tick;

        private void Update() => _tick?.Invoke();
    }
}
