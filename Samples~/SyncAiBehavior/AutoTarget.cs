using UnityEngine;

namespace KidzDev.Unity.StateMachine.SyncAiBehavior
{
    /// <summary>
    /// Moves the "player" marker along a figure-8 path automatically.
    /// No input required — the demo is entirely self-running so the FSM drives itself.
    /// </summary>
    [AddComponentMenu("KidzDev/Demo/Auto Target")]
    public sealed class AutoTarget : MonoBehaviour
    {
        [Tooltip("Radius of each lobe of the figure-8.")]
        public float Radius = 6f;

        [Tooltip("Seconds to complete one full figure-8 cycle.")]
        public float Period = 12f;

        // Start partway through the cycle so the target doesn't spawn on top of the guard.
        private float _t = Mathf.PI * 0.5f;

        private void Update()
        {
            _t += Time.deltaTime / Period * (2f * Mathf.PI);

            // Lissajous figure-8: x = sin(t), z = sin(2t) * 0.5
            float x = Mathf.Sin(_t) * Radius;
            float z = Mathf.Sin(2f * _t) * Radius * 0.5f;

            transform.position = new Vector3(x, transform.position.y, z);
        }
    }
}
