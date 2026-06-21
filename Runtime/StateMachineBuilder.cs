using System;
using System.Collections.Generic;

namespace KidzDev.Unity.StateMachine
{
    /// <summary>
    /// Fluent builder for <see cref="StateMachine{TState}"/>.
    /// </summary>
    /// <typeparam name="TState">Enum identifying states.</typeparam>
    /// <example>
    /// <code>
    /// var sm = new StateMachineBuilder&lt;AppState&gt;()
    ///     .AddState(AppState.Menu,     onEnter: ShowMenu,  onExit: HideMenu)
    ///     .AddState(AppState.Gameplay, onEnter: StartGame, onExit: StopGame, onTick: UpdateGame)
    ///     .Permit(AppState.Menu, AppState.Gameplay)
    ///     .Permit(AppState.Gameplay, AppState.Menu)
    ///     .EnableLogging()
    ///     .Build();
    /// </code>
    /// </example>
    public sealed class StateMachineBuilder<TState> where TState : struct, Enum
    {
        private readonly List<IState<TState>> _states = new List<IState<TState>>();
        private readonly List<(TState from, TState[] to, Func<bool> guard)> _permits
            = new List<(TState, TState[], Func<bool>)>();
        private bool _enableLogging;
        private Action<string> _logHandler;

        /// <summary>Registers a state object that implements <see cref="IState{TState}"/>.</summary>
        public StateMachineBuilder<TState> AddState(IState<TState> state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            _states.Add(state);
            return this;
        }

        /// <summary>Creates and registers a <see cref="DelegateState{TState}"/> from inline callbacks.</summary>
        public StateMachineBuilder<TState> AddState(
            TState key,
            Action onEnter = null,
            Action onExit = null,
            Action onTick = null)
        {
            _states.Add(new DelegateState<TState>(key, onEnter, onExit, onTick));
            return this;
        }

        /// <summary>Declares one or more legal outgoing transitions from <paramref name="from"/>.</summary>
        public StateMachineBuilder<TState> Permit(TState from, params TState[] to)
        {
            _permits.Add((from, to, null));
            return this;
        }

        /// <summary>Declares a legal transition with a runtime guard predicate.</summary>
        public StateMachineBuilder<TState> Permit(TState from, TState to, Func<bool> guard)
        {
            if (guard == null) throw new ArgumentNullException(nameof(guard));
            _permits.Add((from, new[] { to }, guard));
            return this;
        }

        /// <summary>Enables diagnostic logging, optionally routing messages to a custom handler.</summary>
        public StateMachineBuilder<TState> EnableLogging(Action<string> handler = null)
        {
            _enableLogging = true;
            _logHandler = handler;
            return this;
        }

        /// <summary>Constructs and returns the configured <see cref="StateMachine{TState}"/>.</summary>
        public StateMachine<TState> Build()
        {
            var sm = new StateMachine<TState>
            {
                EnableLogging = _enableLogging,
                LogHandler = _logHandler,
            };

            foreach (var state in _states) sm.Register(state);

            foreach (var (from, to, guard) in _permits)
            {
                if (guard != null)
                    sm.Permit(from, to[0], guard);
                else
                    sm.Permit(from, to);
            }

            return sm;
        }
    }
}
