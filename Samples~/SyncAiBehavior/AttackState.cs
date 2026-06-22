using UnityEngine;

namespace KidzDev.Unity.StateMachine.SyncAiBehavior
{
    /// <summary>
    /// Guard is in attack range. Pulses scale each frame and faces the target.
    /// The guard's health drains here (simulating the player counter-attacking);
    /// when health drops below the threshold the machine transitions to Flee.
    /// </summary>
    public sealed class AttackState : IState<AiState>
    {
        private readonly GuardAgent _agent;
        private float _pulseTime;

        public AiState Key => AiState.Attack;

        public AttackState(GuardAgent agent) { _agent = agent; }

        public void Enter()
        {
            _agent.SetColor(new Color(1f, 0.2f, 0.2f)); // red
            _agent.SetLabel("ATTACK");
            _pulseTime = 0f;
        }

        public void Exit()
        {
            _agent.transform.localScale = Vector3.one;
        }

        public void Tick()
        {
            if (_agent.Target == null) return;

            // Face target
            var dir = _agent.Target.position - _agent.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
                _agent.transform.rotation = Quaternion.Slerp(
                    _agent.transform.rotation,
                    Quaternion.LookRotation(dir),
                    15f * Time.deltaTime);

            // Pulse scale
            _pulseTime += Time.deltaTime * 8f;
            float s = 1f + Mathf.Sin(_pulseTime) * 0.12f;
            _agent.transform.localScale = new Vector3(s, s, s);
        }
    }
}
