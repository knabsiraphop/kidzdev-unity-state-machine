using UnityEngine;

namespace KidzDev.Unity.StateMachine.SyncAiBehavior
{
    /// <summary>
    /// Moves the guard directly toward the target.
    /// Speed increases versus patrol to feel responsive.
    /// </summary>
    public sealed class ChaseState : IState<AiState>
    {
        private readonly GuardAgent _agent;

        public AiState Key => AiState.Chase;

        public ChaseState(GuardAgent agent) { _agent = agent; }

        public void Enter()
        {
            _agent.SetColor(new Color(1f, 0.85f, 0f)); // yellow
            _agent.SetLabel("CHASE");
        }

        public void Exit() { }

        public void Tick()
        {
            if (_agent.Target == null) return;

            var dest = _agent.Target.position;
            dest.y = _agent.transform.position.y;

            _agent.transform.position = Vector3.MoveTowards(
                _agent.transform.position, dest, _agent.MoveSpeed * 1.6f * Time.deltaTime);

            var dir = dest - _agent.transform.position;
            if (dir.sqrMagnitude > 0.001f)
                _agent.transform.rotation = Quaternion.Slerp(
                    _agent.transform.rotation,
                    Quaternion.LookRotation(dir),
                    12f * Time.deltaTime);
        }
    }
}
