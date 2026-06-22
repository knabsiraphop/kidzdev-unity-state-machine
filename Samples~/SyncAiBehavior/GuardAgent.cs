using UnityEngine;
using UnityEngine.UI;

namespace KidzDev.Unity.StateMachine.SyncAiBehavior
{
    /// <summary>
    /// Enemy guard whose behavior is driven by a <see cref="StateMachine{TState}"/>.
    ///
    /// <b>Why sync?</b> Every transition is instant — no animation to await, no resource to load.
    /// <c>Change()</c> returns immediately; all per-state work runs each frame inside <c>Tick()</c>.
    /// Compare with the <c>AsyncUiFlow</c> sample where transitions themselves take time (fades).
    ///
    /// <b>Graph highlights:</b>
    /// <list type="bullet">
    ///   <item>Patrol ↔ Chase ↔ Attack — normal combat escalation.</item>
    ///   <item>Chase → Flee and Attack → Flee carry a guard predicate: only permitted when
    ///         <see cref="Health"/> &lt; <see cref="FleeHealthThreshold"/>. The machine enforces
    ///         this declaratively; the transition is simply blocked when health is fine.</item>
    ///   <item>Flee → Patrol once enough distance is gained.</item>
    /// </list>
    /// </summary>
    [AddComponentMenu("KidzDev/Demo/Guard Agent")]
    public sealed class GuardAgent : MonoBehaviour
    {
        [Header("Targets")]
        public Transform[] Waypoints;
        public Transform Target;

        [Header("Ranges")]
        public float DetectRange = 8f;
        public float AttackRange = 2.5f;
        public float SafeRange = 12f;

        [Header("Stats")]
        public float MoveSpeed = 3f;
        [Range(0f, 100f)] public float Health = 100f;
        public float FleeHealthThreshold = 35f;
        public float DamagePerSecond = 20f;
        public float RegenPerSecond = 10f;

        [Header("UI")]
        public Image HealthBarFill;
        public Text StateLabel;

        private StateMachine<AiState> _sm;
        private Renderer _renderer;

        private void Awake()
        {
            _renderer = GetComponent<Renderer>();

            _sm = new StateMachineBuilder<AiState>()
                .AddState(new PatrolState(this))
                .AddState(new ChaseState(this))
                .AddState(new AttackState(this))
                .AddState(new FleeState(this))
                // Legal transition graph
                .Permit(AiState.Patrol, AiState.Chase)
                .Permit(AiState.Chase,  AiState.Attack)
                .Permit(AiState.Chase,  AiState.Flee,   guard: () => Health < FleeHealthThreshold)
                .Permit(AiState.Attack, AiState.Chase)
                .Permit(AiState.Attack, AiState.Flee,   guard: () => Health < FleeHealthThreshold)
                .Permit(AiState.Flee,   AiState.Patrol)
                .EnableLogging()
                .Build();

            _sm.OnStateChanged += (from, to) =>
                Debug.Log($"[GuardAgent] {from} → {to}  (health {Health:F0})");
        }

        private void Start() => _sm.Start(AiState.Patrol);

        private void Update()
        {
            if (Target == null) return;

            float dist = Vector3.Distance(transform.position, Target.position);

            // Health drain in combat, regen when safe
            switch (_sm.Current)
            {
                case AiState.Attack:
                    Health = Mathf.Max(0f, Health - DamagePerSecond * Time.deltaTime);
                    break;
                case AiState.Patrol:
                case AiState.Flee:
                    Health = Mathf.Min(100f, Health + RegenPerSecond * Time.deltaTime);
                    break;
            }

            // Evaluate transitions (TryChange is a no-op for blocked graph edges)
            switch (_sm.Current)
            {
                case AiState.Patrol:
                    if (dist < DetectRange) _sm.TryChange(AiState.Chase);
                    break;
                case AiState.Chase:
                    if (dist < AttackRange)              _sm.TryChange(AiState.Attack);
                    else if (Health < FleeHealthThreshold) _sm.TryChange(AiState.Flee);
                    break;
                case AiState.Attack:
                    if (dist > AttackRange * 1.3f)         _sm.TryChange(AiState.Chase);
                    else if (Health < FleeHealthThreshold)  _sm.TryChange(AiState.Flee);
                    break;
                case AiState.Flee:
                    if (dist > SafeRange) _sm.TryChange(AiState.Patrol);
                    break;
            }

            _sm.Tick();

            UpdateHUD();
        }

        private void OnDestroy() => _sm.Dispose();

        private void UpdateHUD()
        {
            if (HealthBarFill != null)
                HealthBarFill.fillAmount = Health / 100f;
        }

        public void SetColor(Color color)
        {
            if (_renderer != null) _renderer.material.color = color;
        }

        public void SetLabel(string text)
        {
            if (StateLabel != null) StateLabel.text = text;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, DetectRange);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, AttackRange);
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position, SafeRange);
        }
    }
}
