using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace KidzDev.Unity.StateMachine.Demo
{
    /// <summary>
    /// An async state that represents one UI panel. EnterAsync fades the <see cref="CanvasGroup"/> in;
    /// ExitAsync fades it out. Uses a bare UniTask lerp so there are no extra animation dependencies.
    /// </summary>
    public sealed class ScreenState : IAsyncState<AppScreen>
    {
        private readonly CanvasGroup _panel;
        private readonly float _fadeDuration;

        public AppScreen Key { get; }

        /// <param name="key">The <see cref="AppScreen"/> this state represents.</param>
        /// <param name="panel">The <see cref="CanvasGroup"/> to show/hide.</param>
        /// <param name="fadeDuration">Fade time in seconds.</param>
        public ScreenState(AppScreen key, CanvasGroup panel, float fadeDuration = 0.25f)
        {
            Key = key;
            _panel = panel;
            _fadeDuration = fadeDuration;
        }

        /// <inheritdoc/>
        public async UniTask EnterAsync(CancellationToken ct)
        {
            _panel.interactable = false;
            _panel.blocksRaycasts = true;
            await FadeAsync(0f, 1f, ct);
            _panel.interactable = true;
        }

        /// <inheritdoc/>
        public async UniTask ExitAsync(CancellationToken ct)
        {
            _panel.interactable = false;
            await FadeAsync(1f, 0f, ct);
            _panel.blocksRaycasts = false;
        }

        /// <inheritdoc/>
        public void Tick() { }

        private async UniTask FadeAsync(float from, float to, CancellationToken ct)
        {
            if (_fadeDuration <= 0f)
            {
                _panel.alpha = to;
                return;
            }

            float elapsed = 0f;
            _panel.alpha = from;

            while (elapsed < _fadeDuration)
            {
                ct.ThrowIfCancellationRequested();
                elapsed += Time.deltaTime;
                _panel.alpha = Mathf.Lerp(from, to, elapsed / _fadeDuration);
                await UniTask.NextFrame(ct);
            }

            _panel.alpha = to;
        }
    }
}
