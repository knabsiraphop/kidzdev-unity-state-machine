using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace KidzDev.Unity.StateMachine.Demo
{
    /// <summary>
    /// Wires four UI panels to an <see cref="AsyncStateMachine{TState}"/> and demonstrates:
    /// <list type="bullet">
    ///   <item>A declared legal transition graph — illegal jumps are blocked + logged.</item>
    ///   <item><see cref="TransitionPolicy.QueueLatest"/> — rapid button presses during a fade settle on the last-pressed screen.</item>
    ///   <item>Fallback recovery — if a panel's EnterAsync fails the machine falls back to MainMenu.</item>
    /// </list>
    ///
    /// <b>Scene setup:</b>
    /// <list type="number">
    ///   <item>Create a Canvas with four child panels (each with a CanvasGroup): MainMenu, Settings, Gameplay, Pause.</item>
    ///   <item>Add this MonoBehaviour to the Canvas root and wire each <c>*Panel</c> and <c>*Button</c> field in the Inspector.</item>
    ///   <item>Enter Play mode and click the buttons.</item>
    /// </list>
    /// </summary>
    public sealed class UiFlowController : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private CanvasGroup mainMenuPanel;
        [SerializeField] private CanvasGroup settingsPanel;
        [SerializeField] private CanvasGroup gameplayPanel;
        [SerializeField] private CanvasGroup pausePanel;

        [Header("MainMenu Buttons")]
        [SerializeField] private Button toSettingsButton;
        [SerializeField] private Button toGameplayButton;

        [Header("Settings Buttons")]
        [SerializeField] private Button settingsBackButton;

        [Header("Gameplay Buttons")]
        [SerializeField] private Button pauseButton;

        [Header("Pause Buttons")]
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button pauseToMenuButton;

        [Header("Settings")]
        [SerializeField] private float fadeDuration = 0.25f;

        private AsyncStateMachine<AppScreen> _sm;

        private void Awake()
        {
            _sm = new AsyncStateMachineBuilder<AppScreen>()
                .AddState(new ScreenState(AppScreen.MainMenu,  mainMenuPanel,  fadeDuration))
                .AddState(new ScreenState(AppScreen.Settings,  settingsPanel,  fadeDuration))
                .AddState(new ScreenState(AppScreen.Gameplay,  gameplayPanel,  fadeDuration))
                .AddState(new ScreenState(AppScreen.Pause,     pausePanel,     fadeDuration))
                // Legal transition graph — comment this block out to enable permit-all mode
                .Permit(AppScreen.MainMenu,  AppScreen.Settings, AppScreen.Gameplay)
                .Permit(AppScreen.Settings,  AppScreen.MainMenu)
                .Permit(AppScreen.Gameplay,  AppScreen.Pause)
                .Permit(AppScreen.Pause,     AppScreen.Gameplay, AppScreen.MainMenu)
                .WithFallback(AppScreen.MainMenu)
                .WithPolicy(TransitionPolicy.QueueLatest)
                .EnableLogging()
                .Build();

            // Hide all panels instantly before the first fade-in
            SetAlpha(mainMenuPanel, 0f);
            SetAlpha(settingsPanel, 0f);
            SetAlpha(gameplayPanel, 0f);
            SetAlpha(pausePanel,    0f);

            WireButton(toSettingsButton,  AppScreen.Settings);
            WireButton(toGameplayButton,  AppScreen.Gameplay);
            WireButton(settingsBackButton, AppScreen.MainMenu);
            WireButton(pauseButton,       AppScreen.Pause);
            WireButton(resumeButton,      AppScreen.Gameplay);
            WireButton(pauseToMenuButton, AppScreen.MainMenu);
        }

        private async void Start()
        {
            await _sm.StartAsync(AppScreen.MainMenu, destroyCancellationToken);
        }

        private void Update() => _sm.Tick();

        private void OnDestroy() => _sm.Dispose();

        private void WireButton(Button btn, AppScreen target)
        {
            if (btn == null) return;
            btn.onClick.AddListener(() =>
                _sm.ChangeAsync(target, ct: destroyCancellationToken).Forget());
        }

        private static void SetAlpha(CanvasGroup cg, float alpha)
        {
            if (cg == null) return;
            cg.alpha = alpha;
            cg.interactable = alpha > 0f;
            cg.blocksRaycasts = alpha > 0f;
        }
    }
}
