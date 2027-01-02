#nullable enable

using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The start screen in a headset (T-550): a flat ground under the sky, the board with <see cref="DesktopStart"/> in front of the player and the right hand's ray as its mouse. Nobody
    /// walks here but on their own feet.
    /// </summary>
    public sealed class XrLobby : MonoBehaviour
    {
        private const float GroundM = 60;

        private readonly XrControls _controls = new XrControls();
        private readonly XrLatch _latch = new XrLatch();
        private readonly XrComfort _comfort = new XrComfort();
        private readonly XrOpening _opening = new XrOpening();
        private XrShade _shade = null!;
        private PanelRenderer? _panel;
        private XrPicture _picture = null!;
        private Transform _stage = null!;
        private DesktopStart? _start;
        private bool _placed;

        /// <summary>The play space.</summary>
        public XrRoom Room { get; private set; } = null!;

        /// <summary>The first pictures, which are black behind the board, are over.</summary>
        internal bool Opened => _opening.Open;

        /// <summary>The board, once the panel is loaded.</summary>
        internal XrScreen? Screen { get; private set; }

        /// <summary>Opens it in the scene of <paramref name="panel"/>, whose main camera becomes the head.</summary>
        public static XrLobby Open(PanelRenderer panel)
        {
            var lobby = panel.gameObject.AddComponent<XrLobby>();
            lobby._panel = panel;
            lobby._picture = XrPicture.Of(panel);
            var eye = Camera.main != null ? Camera.main : new GameObject("Eye", typeof(Camera)) { tag = "MainCamera" }.GetComponent<Camera>();
            (eye.clearFlags, eye.backgroundColor) = (CameraClearFlags.SolidColor, SceneLighting.Sky);
            lobby.Room = XrRoom.Around(eye);
            lobby._shade = XrShade.On(eye.transform);
            lobby._shade.Close(); // before the first picture; the board lies over it
            lobby._stage = new GameObject("Stage").transform;
            SceneLighting.Apply(lobby._stage);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ground.name = "Ground";
            ground.transform.SetParent(lobby._stage, false);
            ground.transform.localRotation = Quaternion.Euler(90, 0, 0);
            ground.transform.localScale = new Vector3(GroundM, GroundM, 1);
            SiteBuilder.DestroyNow(ground.GetComponent<Collider>());
            if (SiteBuilder.MaterialFor(new Color(0.45f, 0.47f, 0.45f), Paint) is { } paint)
            {
                ground.GetComponent<Renderer>().sharedMaterial = paint;
            }
            return lobby;
        }

        private static readonly System.Collections.Generic.Dictionary<Color32, Material> Paint = new System.Collections.Generic.Dictionary<Color32, Material>();

        /// <summary>The panel's tree is loaded: <paramref name="root"/> is drawn on the board.</summary>
        internal void Show(VisualElement root)
        {
            Screen?.Dispose();
            Screen = new XrScreen(_panel, root, null, null);
            _start = root.Q<DesktopStart>();
            _placed = false;
        }

        private void LateUpdate()
        {
            if (_opening.Covers(Time.unscaledDeltaTime, Room.Tracked, !MaterialWarmUp.Runs))
            {
                _comfort.Blink();
            }
            _shade.Show(_comfort.Tick(Time.deltaTime, 0, false), Color.clear);
            if (Screen is not { } screen)
            {
                return;
            }
            var anew = Room.Devices.TakeRecentred();
            if (anew || (!_placed && Room.Tracked))
            {
                _placed = Room.Tracked;
                screen.Replace();
            }
            _start?.ShowFloor(Room.Devices.FloorKnown);
            _start?.ShowHands(Room.Left.Tracked && Room.Right.Tracked);
            screen.Place(Time.deltaTime, Room, true);
            var commands = _controls.Read(Room.Devices.Read(), true, Time.deltaTime, _start?.Page ?? 0);
            if (commands.Frame.Pause)
            {
                DropList.TakesEscape(); // B closes an open list; there is nothing else to go back to
            }
            _latch.Add(commands);
            var (press, scroll) = _latch.Take();
            Room.Laser(screen.Point(Room.Right.Tracked ? Room.Right.Ray : (Ray?)null, press, scroll) ?? 2, true);
        }

        private void OnDestroy()
        {
            Screen?.Dispose();
            _picture.Dispose();
        }
    }
}
