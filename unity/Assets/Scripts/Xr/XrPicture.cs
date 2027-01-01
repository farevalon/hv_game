#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>The parts of the one picture that holds the headset's panels.</summary>
    public enum XrPart
    {
        /// <summary>The dialogs and the start screen (<see cref="XrBoards.Dialog"/>).</summary>
        Dialog,

        /// <summary>Task, status and tools above the left hand (<see cref="XrBoards.Hand"/>).</summary>
        Hand,

        /// <summary>The message and the prompt (<see cref="XrBoards.View"/>).</summary>
        View,

        /// <summary>The thermographic camera's screen (<see cref="XrBoards.Finder"/>).</summary>
        Finder,
    }

    /// <summary>
    /// The headset's panels as one picture (T-550): the game's one panel is drawn into it instead of onto a window, each board has its rectangle there and shows
    /// only that (<see cref="XrBoard"/>). One picture, because one panel has one. While it lives, the panel settings of both scenes draw into it; afterwards they
    /// are as before.
    /// </summary>
    internal sealed class XrPicture : IDisposable
    {
        /// <summary>The whole picture in the boards' units.</summary>
        public static readonly Vector2Int Units = new Vector2Int(1920, 1240);

        /// <summary>The signs above the stations (<see cref="WorldSigns"/>) have the corner that no board needs: so many, each so wide and high, units.</summary>
        public const int Signs = 18, SignUnits = 120;

        private const int SignsPerRow = 6;

        // No screen: while the picture is not drawn, the panel has no picture, and without one it would go to the display.
        private const int NoDisplay = 7;

        private static readonly Dictionary<XrPart, (BoardPlan Plan, int X, int Y)> Parts = new Dictionary<XrPart, (BoardPlan, int, int)>
        {
            [XrPart.Dialog] = (XrBoards.Dialog, 0, 0),
            [XrPart.Hand] = (XrBoards.Hand, XrBoards.Dialog.UnitsX, 0),
            [XrPart.View] = (XrBoards.View, 0, XrBoards.Dialog.UnitsY),
            [XrPart.Finder] = (XrBoards.Finder, XrBoards.View.UnitsX, XrBoards.Dialog.UnitsY),
        };

        private sealed class Use
        {
            public RenderTexture Picture = null!;
            public PanelSettings? Settings;
            public PanelScaleMode Mode;
            public float Scale;
            public bool Clear, Draws;
            public int Display;
            public int Users;
        }

        private static Use? _now;

        private readonly Use _use;
        private bool _gone;

        private XrPicture(Use use)
        {
            _use = use;
            use.Users++;
            Wake(); // the user before may have let it rest
        }

        // Domain reload is off: a picture of an earlier play session is gone.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _now = null;

        /// <summary>Draws the panel of <paramref name="panel"/> into the picture from now on. The next scene may start before the last one is gone: then both share it.</summary>
        public static XrPicture Of(PanelRenderer? panel)
        {
            if (_now != null)
            {
                return new XrPicture(_now);
            }
            var picture = new RenderTexture(Mathf.RoundToInt(Units.x * (float)XrBoards.Sharpness), Mathf.RoundToInt(Units.y * (float)XrBoards.Sharpness), 24,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "Headset panels", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            _now = new Use { Picture = picture };
            var settings = panel != null ? panel.panelSettings : null;
            if (settings != null)
            {
                (_now.Settings, _now.Mode, _now.Scale, _now.Clear, _now.Display) = (settings, settings.scaleMode, settings.scale, settings.clearColor, settings.targetDisplay);
                settings.scaleMode = PanelScaleMode.ConstantPixelSize;
                settings.scale = (float)XrBoards.Sharpness;
                settings.clearColor = true;
                if (KioskScreen.Draws(SystemInfo.graphicsDeviceType))
                {
                    (settings.targetTexture, settings.targetDisplay, _now.Draws) = (picture, NoDisplay, true);
                }
            }
            return new XrPicture(_now);
        }

        /// <summary>The picture.</summary>
        public RenderTexture Picture => _use.Picture;

        /// <summary>The picture in use, or null outside a headset.</summary>
        public static RenderTexture? Current => _now?.Picture;

        /// <summary>The panels are drawn in this frame, or stay as they are in the picture. Called after everything that changes them; <see cref="Wake"/> ends the rest.</summary>
        public void Draw(bool now)
        {
            if (_use.Draws && !now && _use.Settings is { } settings && settings != null)
            {
                settings.targetTexture = null; // UI Toolkit draws a panel with a picture in every frame, whether it changed or not
            }
        }

        /// <summary>In every frame before the panels are laid out: they are as large as their picture, so they must have it then.</summary>
        public static void Wake()
        {
            if (_now is { Draws: true, Settings: { } settings } && settings != null && settings.targetTexture != _now.Picture)
            {
                settings.targetTexture = _now.Picture;
            }
        }

        /// <summary>The rectangle of sign <paramref name="i"/>, units from the upper left corner.</summary>
        public static Rect SignArea(int i) =>
            new Rect(XrBoards.View.UnitsX + XrBoards.Finder.UnitsX + i % SignsPerRow * SignUnits, XrBoards.Dialog.UnitsY + i / SignsPerRow * SignUnits, SignUnits, SignUnits);

        /// <summary>The layout of a board.</summary>
        public static BoardPlan PlanOf(XrPart part) => Parts[part].Plan;

        /// <summary>The board's rectangle in the picture, units from the upper left corner.</summary>
        public static Rect AreaOf(XrPart part)
        {
            var (plan, x, y) = Parts[part];
            return new Rect(x, y, plan.UnitsX, plan.UnitsY);
        }

        /// <summary>An element of <paramref name="root"/> as large as the board and where it is in the picture; made at the first call.</summary>
        public static VisualElement HostOf(VisualElement root, XrPart part)
        {
            var name = $"board-{part}".ToLowerInvariant();
            if (root.Q(name) is { } known)
            {
                return known;
            }
            var area = AreaOf(part);
            var host = Dt.Box("dt-board", name).In(root);
            host.style.position = Position.Absolute;
            host.style.overflow = Overflow.Hidden;
            host.style.left = area.x;
            host.style.top = area.y;
            host.style.width = area.width;
            host.style.height = area.height;
            return host;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_gone)
            {
                return;
            }
            _gone = true;
            if (--_use.Users > 0)
            {
                Wake(); // nobody else would do it for a start screen that is there already
                return;
            }
            if (_now == _use)
            {
                _now = null;
            }
            if (_use.Settings is { } settings && settings != null)
            {
                settings.targetTexture = null;
                settings.targetDisplay = _use.Display;
                settings.scaleMode = _use.Mode;
                settings.scale = _use.Scale;
                settings.clearColor = _use.Clear;
            }
            SiteBuilder.DestroyNow(_use.Picture);
        }
    }

    /// <summary>
    /// The right hand's ray as the mouse of a panel in the picture (T-550). The events go straight to the panel, as no window has a pointer over it: UI Toolkit
    /// then does all the rest, as with a mouse. No device, so nothing of it can reach the world.
    /// </summary>
    internal sealed class XrPointer
    {
        /// <summary>How far a step of the stick scrolls, units.</summary>
        public const float ScrollUnits = 60;

        private static readonly Vector2 Away = new Vector2(-1, -1);

        private Vector2 _at = Away;
        private bool _held, _pressed; // the hand's button; the button the panel knows of

        /// <summary>
        /// The pointer is at <paramref name="at"/> in the picture's units, or beside the board (null); <paramref name="press"/>: the button is down;
        /// <paramref name="scroll"/>: steps down (+) or up (−).
        /// </summary>
        public void Tick(VisualElement root, Vector2? at, bool press, int scroll)
        {
            var panel = root.panel;
            if (panel == null)
            {
                return;
            }
            var to = at ?? Away;
            if (to != _at)
            {
                using var move = PointerMoveEvent.GetPooled(Mouse(EventType.MouseMove, to, to - _at));
                _at = to;
                panel.visualTree.SendEvent(move);
            }
            if (at is { } here && scroll != 0)
            {
                Scroll(panel, here, scroll);
            }
            if (press == _held)
            {
                return;
            }
            _held = press;
            if (press && at != null) // a press must begin on the board; its release always counts
            {
                _pressed = true;
                using var down = PointerDownEvent.GetPooled(Mouse(EventType.MouseDown, _at, Vector2.zero));
                panel.visualTree.SendEvent(down);
            }
            else if (!press && _pressed)
            {
                _pressed = false;
                using var up = PointerUpEvent.GetPooled(Mouse(EventType.MouseUp, _at, Vector2.zero));
                panel.visualTree.SendEvent(up);
            }
        }

        private static Event Mouse(EventType type, Vector2 at, Vector2 moved) => new Event { type = type, mousePosition = at, delta = moved, button = 0, clickCount = 1 };

        private static void Scroll(IPanel panel, Vector2 at, int steps)
        {
            var element = panel.Pick(at);
            var view = element as ScrollView ?? element?.GetFirstAncestorOfType<ScrollView>();
            for (var up = element; view == null && up != null; up = up.parent) // the heading or a button below: the dialog has one part that scrolls
            {
                view = up.Q<ScrollView>();
            }
            if (view != null)
            {
                var most = Mathf.Max(0, view.contentContainer.layout.height - view.contentViewport.layout.height);
                view.scrollOffset = new Vector2(view.scrollOffset.x, Mathf.Clamp(view.scrollOffset.y + steps * ScrollUnits, 0, most));
            }
        }
    }
}
