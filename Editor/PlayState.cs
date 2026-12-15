using UnityEditor;
using UnityEngine;

namespace Forcoss.FrameNote
{
    internal interface IGameInput
    {
        bool Paused { get; set; }
        bool Visible { get; set; }
        CursorLockMode Lock { get; set; }
        void Focus();
    }

    internal sealed class GameInput : IGameInput
    {
        private readonly EditorWindow _game;
        public GameInput(EditorWindow game) => _game = game;
        public bool Paused { get => EditorApplication.isPaused; set => EditorApplication.isPaused = value; }
        public bool Visible { get => Cursor.visible; set => Cursor.visible = value; }
        public CursorLockMode Lock { get => Cursor.lockState; set => Cursor.lockState = value; }
        public void Focus()
        {
            if (_game)
                _game.Focus();
        }
    }

    internal sealed class PlayState
    {
        private readonly IGameInput _input;
        private readonly CursorLockMode _lock;
        private readonly bool _visible;
        private bool _active;

        internal bool WasPaused { get; }

        internal PlayState(IGameInput input)
        {
            _input = input;
            WasPaused = input.Paused;
            _visible = input.Visible;
            _lock = input.Lock;
        }

        internal void Freeze()
        {
            _active = true;
            _input.Paused = true;
            _input.Lock = CursorLockMode.None;
            _input.Visible = true;
        }

        internal void Restore(bool focus)
        {
            if (!_active)
                return;
            _active = false;
            try
            {
                if (focus)
                    _input.Focus();
            }
            finally
            {
                try
                {
                    _input.Lock = _lock;
                    _input.Visible = _visible;
                }
                finally
                {
                    _input.Paused = WasPaused;
                }
            }
        }
    }
}
