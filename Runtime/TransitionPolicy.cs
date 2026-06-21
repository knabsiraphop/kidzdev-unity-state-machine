namespace KidzDev.Unity.StateMachine
{
    /// <summary>
    /// Controls the behaviour of <see cref="AsyncStateMachine{TState}.ChangeAsync"/> when a transition
    /// is already in flight.
    /// </summary>
    public enum TransitionPolicy
    {
        /// <summary>
        /// The incoming request is logged and discarded. The in-flight transition continues unchanged.
        /// Use this when overlapping requests indicate a bug or when the caller handles de-duplication.
        /// </summary>
        Reject,

        /// <summary>
        /// The incoming request overwrites a single pending slot — <em>latest wins</em>.
        /// Intermediate rapid requests are dropped; once the current transition settles the machine
        /// drains the pending slot iteratively (never recursively).
        /// Use this for UI buttons where mashing should land on the last-pressed screen, not animate
        /// through every intermediate screen.
        /// </summary>
        QueueLatest,
    }
}
