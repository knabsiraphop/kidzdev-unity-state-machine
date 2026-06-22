using UnityEngine;

namespace KidzDev.Unity.StateMachine.SyncAiBehavior
{
    /// <summary>
    /// Walks the guard through its patrol waypoints in order.
    /// Movement happens inside <see cref="Tick"/> every frame — the sync machine's hot path.
    /// </summary>
    public sealed class PatrolState : IState<AiState>
    {
        private readonly GuardAgent _agent;
        private int _waypointIndex;

        public AiState Key => AiState.Patrol;

        public PatrolState(GuardAgent agent) { _agent = agent; }

        public void Enter()
        {
            _agent.SetColor(new Color(0.3f, 0.6f, 1f)); // blue
            _agent.SetLabel("PATROL");
        }

        public void Exit() { }

        public void Tick()
        {
            if (_agent.Waypoints == null || _agent.Waypoints.Length == 0) return;

            var dest = _agent.Waypoints[_waypointIndex].position;
            dest.y = _agent.transform.position.y;
            _agent.transform.position = Vector3.MoveTowards(
                _agent.transform.position, dest, _agent.MoveSpeed * Time.deltaTime);

            if (Vector3.Distance(_agent.transform.position, dest) < 0.15f)
                _waypointIndex = (_waypointIndex + 1) % _agent.Waypoints.Length;

            FaceDirection(_agent.transform.position - dest);
        }

        private void FaceDirection(Vector3 dir)
        {
            if (dir.sqrMagnitude < 0.001f) return;
            _agent.transform.rotation = Quaternion.Slerp(
                _agent.transform.rotation,
                Quaternion.LookRotation(dir),
                10f * Time.deltaTime);
        }
    }
}
