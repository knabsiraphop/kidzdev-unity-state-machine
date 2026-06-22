namespace KidzDev.Unity.StateMachine.SyncAiBehavior
{
    /// <summary>
    /// States for the guard enemy AI.
    /// Transitions are declared in <see cref="GuardAgent"/> via <c>Permit</c>; the
    /// Flee edges carry a guard predicate so the machine only allows fleeing when health is critical.
    /// </summary>
    public enum AiState
    {
        Patrol,
        Chase,
        Attack,
        Flee,
    }
}
