namespace KidzDev.Unity.StateMachine.AsyncUiFlow
{
    /// <summary>
    /// Identifies each UI panel in the async UI flow demo.
    /// Legal transitions are declared in <see cref="UiFlowController"/> via <c>Permit</c>.
    /// </summary>
    public enum AppScreen
    {
        MainMenu,
        Settings,
        Gameplay,
        Pause,
    }
}
