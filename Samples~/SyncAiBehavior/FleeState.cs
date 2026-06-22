using UnityEngine;

namespace KidzDev.Unity.StateMachine.SyncAiBehavior
{
    /// <summary>
    /// Guard runs directly away from the target at high speed.
    /// Health regenerates here; once enough distance is gained the machine returns to Patrol.
    /// </summary>
    public sealed class FleeState : IState<AiState>
    {
        private readonly GuardAgent _agent;

        public AiState Key => AiState.Flee;

        public FleeState(GuardAgent agent) { _agent = agent; }

        public void Enter()
        {
            _agent.SetColor(new Color(0.3f, 1f, 0.4f)); // green
            _agent.SetLabel("FLEE");
        }

        public void Exit() { }

        public void Tick()
        {
            if (_agent.Target == null) return;

            var away = _agent.transform.position - _agent.Target.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f) away = Vector3.forward;

            _agent.transform.position += away.normalized * _agent.MoveSpeed * 2f * Time.deltaTime;

            _agent.transform.rotation = Quaternion.Slerp(
                _agent.transform.rotation,
                Quaternion.LookRotation(away),
                12f * Time.deltaTime);
        }
    }
}
