namespace KidzDev.Unity.StateMachine.Demo
{
    /// <summary>
    /// Identifies each UI panel in the demo flow.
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
