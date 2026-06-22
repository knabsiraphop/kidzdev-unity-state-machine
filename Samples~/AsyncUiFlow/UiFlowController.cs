using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace KidzDev.Unity.StateMachine.AsyncUiFlow
{
    /// <summary>
    /// Drives four UI panels with an <see cref="AsyncStateMachine{TState}"/> to demonstrate:
    /// <list type="bullet">
    ///   <item>CanvasGroup fade-in/out per state — transitions take time (async).</item>
    ///   <item>A declared legal transition graph — illegal jumps are blocked and logged.</item>
    ///   <item><see cref="TransitionPolicy.QueueLatest"/> — rapid button presses during a fade
    ///         coalesce to the last press instead of queuing a chain of fades.</item>
    ///   <item>Fallback recovery — if a panel's EnterAsync throws, the machine returns to MainMenu.</item>
    /// </list>
    /// <b>Use async when:</b> transitions themselves take time (animations, resource loads, cutscenes).
    /// Compare with <c>SyncAiBehavior</c> where transitions are instant and work lives in <c>Tick()</c>.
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
                .Permit(AppScreen.MainMenu,  AppScreen.Settings, AppScreen.Gameplay)
                .Permit(AppScreen.Settings,  AppScreen.MainMenu)
                .Permit(AppScreen.Gameplay,  AppScreen.Pause)
                .Permit(AppScreen.Pause,     AppScreen.Gameplay, AppScreen.MainMenu)
                .WithFallback(AppScreen.MainMenu)
                .WithPolicy(TransitionPolicy.QueueLatest)
                .EnableLogging()
                .Build();

            SetAlpha(mainMenuPanel, 0f);
            SetAlpha(settingsPanel, 0f);
            SetAlpha(gameplayPanel, 0f);
            SetAlpha(pausePanel,    0f);

            WireButton(toSettingsButton,   AppScreen.Settings);
            WireButton(toGameplayButton,   AppScreen.Gameplay);
            WireButton(settingsBackButton, AppScreen.MainMenu);
            WireButton(pauseButton,        AppScreen.Pause);
            WireButton(resumeButton,       AppScreen.Gameplay);
            WireButton(pauseToMenuButton,  AppScreen.MainMenu);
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
