#nullable enable

using UnityEngine;
using UnityEngine.InputSystem;

namespace HvGame.Game
{
    /// <summary>
    /// Mouse look over remote desktop (<see cref="RemoteMouse"/>, T-418): the pointer stays free, and dragging with the left
    /// button turns the view. The pointer comes from the UI map's Point and Click. While the option is on, nothing captures
    /// the pointer (<see cref="CursorLock.Free"/>).
    /// </summary>
    internal sealed class RemoteMouseLook : MonoBehaviour
    {
        private readonly FreePointer _pointer = new FreePointer();
        private GameRunner? _runner;
        private InputAction? _point, _click;

        /// <summary>The view was turned with it in this run.</summary>
        public bool Looked { get; private set; }

        /// <summary>Adds it to <paramref name="runner"/>'s object.</summary>
        public static RemoteMouseLook AddTo(GameRunner runner)
        {
            var look = runner.gameObject.AddComponent<RemoteMouseLook>();
            look._runner = runner;
            var asset = PanelInput.AssetOf(runner);
            look._point = PanelInput.Ui(asset, "Point");
            look._click = PanelInput.Ui(asset, "Click");
            return look;
        }

        private void Update()
        {
            var player = _runner != null ? _runner.Player : null;
            if (player == null || _point == null || _click == null)
            {
                return;
            }
            if (!CursorLock.Free)
            {
                _pointer.Release();
                return;
            }
            if (CursorLock.Locked)
            {
                CursorLock.Release();
            }
            _point.Enable();
            _click.Enable();
            var at = _point.ReadValue<Vector2>();
            var down = _click.IsPressed();
            var now = Time.unscaledTimeAsDouble;
            var blocked = !player.InputEnabled || !player.Active;
            if (_click.WasPressedThisFrame()) // also when it was let go and pressed elsewhere since the last frame
            {
                _pointer.Press(at.x, at.y, now, blocked);
            }
            var (x, y) = _pointer.Move(at.x, at.y, now, blocked, down);
            if (x != 0 || y != 0)
            {
                Looked = true;
                player.Turn(new Vector2((float)x, (float)y), true, Time.deltaTime);
            }
            var (edgeX, edgeY) = _pointer.Edge(Screen.width, Screen.height, now);
            if (edgeX != 0 || edgeY != 0)
            {
                player.Turn(new Vector2((float)edgeX, (float)edgeY), false, Mathf.Min(Time.deltaTime, PlayerMotion.MaxStepSeconds));
            }
        }
    }
}
