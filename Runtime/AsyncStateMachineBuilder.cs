using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace KidzDev.Unity.StateMachine
{
    /// <summary>
    /// Fluent builder for <see cref="AsyncStateMachine{TState}"/>.
    /// </summary>
    /// <typeparam name="TState">Enum identifying states.</typeparam>
    /// <example>
    /// <code>
    /// var asm = new AsyncStateMachineBuilder&lt;AppScreen&gt;()
    ///     .AddState(new MenuState())
    ///     .AddState(AppScreen.Settings,
    ///         onEnter: ct => FadeIn(settingsPanel, ct),
    ///         onExit:  ct => FadeOut(settingsPanel, ct))
    ///     .Permit(AppScreen.Menu, AppScreen.Settings)
    ///     .Permit(AppScreen.Settings, AppScreen.Menu)
    ///     .WithFallback(AppScreen.Menu)
    ///     .WithPolicy(TransitionPolicy.QueueLatest)
    ///     .EnableLogging()
    ///     .Build();
    /// </code>
    /// </example>
    public sealed class AsyncStateMachineBuilder<TState> where TState : struct, Enum
    {
        private readonly List<IAsyncState<TState>> _states = new List<IAsyncState<TState>>();
        private readonly List<(TState from, TState[] to, Func<bool> guard)> _permits
            = new List<(TState, TState[], Func<bool>)>();
        private TState? _fallback;
        private TransitionPolicy _policy = TransitionPolicy.Reject;
        private bool _enableLogging;
        private Action<string> _logHandler;

        /// <summary>Registers a state object that implements <see cref="IAsyncState{TState}"/>.</summary>
        public AsyncStateMachineBuilder<TState> AddState(IAsyncState<TState> state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            _states.Add(state);
            return this;
        }

        /// <summary>Creates and registers a <see cref="DelegateAsyncState{TState}"/> from inline callbacks.</summary>
        public AsyncStateMachineBuilder<TState> AddState(
            TState key,
            Func<CancellationToken, UniTask> onEnter = null,
            Func<CancellationToken, UniTask> onExit = null,
            Action onTick = null)
        {
            _states.Add(new DelegateAsyncState<TState>(key, onEnter, onExit, onTick));
            return this;
        }

        /// <summary>Declares one or more legal outgoing transitions from <paramref name="from"/>.</summary>
        public AsyncStateMachineBuilder<TState> Permit(TState from, params TState[] to)
        {
            _permits.Add((from, to, null));
            return this;
        }

        /// <summary>Declares a legal transition with a runtime guard predicate.</summary>
        public AsyncStateMachineBuilder<TState> Permit(TState from, TState to, Func<bool> guard)
        {
            if (guard == null) throw new ArgumentNullException(nameof(guard));
            _permits.Add((from, new[] { to }, guard));
            return this;
        }

        /// <summary>Sets the fallback state for Enter-failure recovery.</summary>
        public AsyncStateMachineBuilder<TState> WithFallback(TState key)
        {
            _fallback = key;
            return this;
        }

        /// <summary>Sets the <see cref="TransitionPolicy"/> (default: <see cref="TransitionPolicy.Reject"/>).</summary>
        public AsyncStateMachineBuilder<TState> WithPolicy(TransitionPolicy policy)
        {
            _policy = policy;
            return this;
        }

        /// <summary>Enables diagnostic logging, optionally routing messages to a custom handler.</summary>
        public AsyncStateMachineBuilder<TState> EnableLogging(Action<string> handler = null)
        {
            _enableLogging = true;
            _logHandler = handler;
            return this;
        }

        /// <summary>Constructs and returns the configured <see cref="AsyncStateMachine{TState}"/>.</summary>
        public AsyncStateMachine<TState> Build()
        {
            var asm = new AsyncStateMachine<TState>(_policy)
            {
                EnableLogging = _enableLogging,
                LogHandler = _logHandler,
            };

            foreach (var state in _states) asm.Register(state);

            foreach (var (from, to, guard) in _permits)
            {
                if (guard != null)
                    asm.Permit(from, to[0], guard);
                else
                    asm.Permit(from, to);
            }

            if (_fallback.HasValue) asm.SetFallback(_fallback.Value);

            return asm;
        }
    }
}
