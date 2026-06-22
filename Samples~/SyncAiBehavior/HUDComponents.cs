using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KidzDev.Unity.StateMachine.SyncAiBehavior
{
    /// Updates the numeric HP text each frame from GuardAgent.Health.
    [AddComponentMenu("KidzDev/Demo/HP Text Updater")]
    public sealed class HpTextUpdater : MonoBehaviour
    {
        public GuardAgent Agent;
        public Text HpText;

        private void Update()
        {
            if (Agent != null && HpText != null)
                HpText.text = $"{Agent.Health:F0}";
        }
    }

    /// Watches a state-label Text and appends each change to a history log Text.
    [AddComponentMenu("KidzDev/Demo/State History Logger")]
    public sealed class StateHistoryLogger : MonoBehaviour
    {
        public Text SourceLabel;
        public Text HistoryText;

        private string _prev;
        private readonly List<string> _entries = new();
        private float _t0;

        private void Start()
        {
            _t0   = Time.time;
            _prev = SourceLabel != null ? SourceLabel.text : string.Empty;
            if (_prev.Length > 0)
            {
                _entries.Add($"  0.0s  →  {_prev}");
                if (HistoryText != null) HistoryText.text = string.Join("\n", _entries);
            }
        }

        private void Update()
        {
            if (SourceLabel == null || HistoryText == null) return;

            var cur = SourceLabel.text;
            if (cur == _prev || cur.Length == 0) return;

            _entries.Add($"{Time.time - _t0,5:F1}s  →  {cur}");
            if (_entries.Count > 8) _entries.RemoveAt(0);
            _prev = cur;
            HistoryText.text = string.Join("\n", _entries);
        }
    }
}
