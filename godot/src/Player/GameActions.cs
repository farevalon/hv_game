#nullable enable

using System;
using HvGame.Rules;
using HvGame.Run;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Player
{
    /// <summary>
    /// The one action layer between the player's input and the rules (T-295; docs/godot-v3-research.md Q3): each
    /// physics frame it takes an <see cref="ActionFrame"/> from any device, turns the view, moves the feet among the
    /// run's footprints, calls the rules for E, X, Q, 1–9, the wheel and C, and passes feet x/z and <c>bumped</c> to
    /// <c>Game.Update</c> as main.js's loop does. Only this class calls the rules on the player's behalf; camera data
    /// never reaches them. Pure (no Godot types), so tests drive it headless; <c>DesktopRig</c> and <c>XrRig</c>
    /// read the pose from it.
    /// </summary>
    /// <remarks>
    /// T-338: the UI keys (Esc, I, T, M; E and 1-9 while a dialog is open) go out as <see cref="UiKeyPressed"/> to the
    /// UI, the only owner of the dialogs; <see cref="Paused"/> is derived from the UI's <c>BlocksPlay</c> through
    /// <see cref="Blocks"/>, so there is one pause state. Without a UI (tests, tools) Esc toggles a local pause.
    /// </remarks>
    public sealed class GameActions
    {
        private readonly RunPlan _run;
        private bool _paused;
        private bool _lastPaused;

        // After a respawn or a dialog: ignore an axis until it was let go once (a stick: back in the middle), so what was
        // held through it does not walk on. Run (Shift) is not a direction and counts at once.
        private bool _heldForward, _heldStrafe;

        /// <summary>The action layer of a run, the player at the run's spawn.</summary>
        public GameActions(RunPlan run)
        {
            _run = run ?? throw new ArgumentNullException(nameof(run));
            Mover = new FootprintMover(PlayerMotion.Limit(run.Game.Pool.Layout.AreaM))
            {
                X = run.Spawn.X,
                Z = run.Spawn.Z,
                Obstacles = run.Obstacles(),
            };
            Yaw = run.Spawn.Yaw;
            run.EffectApplied += (_, _) =>
            {
                // main.js: effects can move objects (barrier placed, casualty moved). If one now covers the player, step
                // aside (not on a ladder: its stand may be over a plinth's footprint).
                Mover.Obstacles = run.Obstacles();
                if (!Climbing && Mover.PushOut(Safe))
                {
                    Placed?.Invoke();
                }
            };
            var game = run.Game;
            game.On("climb", e =>
            {
                // Climb steps (C02, C09): feet on the ladder at the step's height, movement locked (main.js:415).
                var info = e.Arg<ClimbInfo>(0);
                (Mover.X, Mover.Z) = (info.X, info.Z);
                Climbing = info.Elevation > 0;
                if (!Climbing)
                {
                    Mover.PushOut(Safe);
                }
                Climbed?.Invoke(info);
                Placed?.Invoke();
            });
            game.On("respawn", e =>
            {
                // main.js:402: back at the approach, out of any obstacle onto a safe spot, facing the station.
                (Mover.X, Mover.Z) = (e.Arg<double>(0), e.Arg<double>(1));
                Climbing = false;
                _heldForward = _heldStrafe = true;
                Mover.PushOut(Safe);
                var station = game.Station;
                if (station != null)
                {
                    var goal = station.Approach;
                    if (game.AtStation(Mover.X, Mover.Z))
                    {
                        foreach (var t in station.Targets.Values)
                        {
                            goal = new FloorPoint(t.X, t.Z);
                            break;
                        }
                    }
                    Yaw = PlayerMotion.YawTowards(Mover.X, Mover.Z, goal.X, goal.Z);
                }
                Pitch = 0;
                Placed?.Invoke();
            });
        }

        /// <summary>The rules' game.</summary>
        public RulesGame Game => _run.Game;

        /// <summary>The feet among the footprints.</summary>
        public FootprintMover Mover { get; }

        /// <summary>Feet x, metres.</summary>
        public double X => Mover.X;

        /// <summary>Feet z, metres.</summary>
        public double Z => Mover.Z;

        /// <summary>Feet height: the rules' <c>Game.Elevation</c> (on a ladder), else 0.</summary>
        public double Elevation => Game.Elevation;

        /// <summary>Heading, radians (controls.js convention: the rig's <c>rotation.y</c>).</summary>
        public double Yaw { get; set; }

        /// <summary>Pitch, radians, positive looking up.</summary>
        public double Pitch { get; set; }

        /// <summary>Puts the player at the approach of <paramref name="station"/>, looking at it (pictures and measurements).</summary>
        public void PlaceAt(HvGame.Stations.StationPlan station)
        {
            (Mover.X, Mover.Z) = station.Approach;
            Yaw = PlayerMotion.YawTowards(station.Approach.X, station.Approach.Z, station.Slot.X, station.Slot.Z);
            Pitch = -0.15;
        }

        /// <summary>V changed the camera mode (the UI stores it).</summary>
        public event Action<ViewMode>? ViewToggled;

        /// <summary>The camera mode.</summary>
        public ViewMode View { get; set; } = ViewMode.Third;

        /// <summary>False in VR: V cannot switch to third person.</summary>
        public bool AllowThirdPerson { get; set; } = true;

        /// <summary>On a ladder: movement locked, looking around allowed (controls.js <c>climbing</c>).</summary>
        public bool Climbing { get; private set; }

        /// <summary>
        /// The UI's <c>BlocksPlay</c> (a dialog is open: start, pause, inventory, question, SCADA, summary, report), or
        /// null without a UI, when Esc toggles a local pause.
        /// </summary>
        public Func<bool>? Blocks { get; set; }

        /// <summary>
        /// Paused: the rules get dt = 0 and the player neither moves nor acts (main.js <c>running = started &amp;&amp;
        /// !ui.open</c>). Derived from <see cref="Blocks"/> when a UI is attached.
        /// </summary>
        public bool Paused => Blocks?.Invoke() ?? _paused;

        /// <summary>
        /// True while the player plays: not <see cref="Paused"/> and the run not finished (after a game over or a
        /// route time-out the report waits, the world passes dt = 0 and ignores play keys).
        /// </summary>
        public bool Running => !Paused && !Game.Finished;

        /// <summary>Horizontal speed of the last frame, m/s (the worker's walk animation).</summary>
        public double Speed { get; private set; }

        /// <summary>How far a stick (or the edge of the window) turned the view in the last physics frame, radians.</summary>
        public (double Yaw, double Pitch) TurnedByStick { get; private set; }

        private double _forward, _strafe; // the direction walked, ramped (Smooth.Ramp)

        /// <summary>True if an obstacle stopped the body in the last frame.</summary>
        public bool Bumped => Mover.Bumped;

        /// <summary>The last frame's rule result (nearest live part, verdict), or null before the first frame.</summary>
        public UpdateResult? Last { get; private set; }

        /// <summary>A UI key was pressed, with its number for <see cref="UiKey.Number"/> (else 0).</summary>
        public event Action<UiKey, int>? UiKeyPressed;

        /// <summary>E on the kiosk's SCADA screen (main.js: the full-screen SCADA view opens, no rule is called).</summary>
        public event Action? ScadaRequested;

        /// <summary>Paused or resumed, with the new state (checked at the end of each <see cref="Step"/>).</summary>
        public event Action<bool>? PauseChanged;

        /// <summary>The player climbed (the station's ladder leans against the structure).</summary>
        public event Action<ClimbInfo>? Climbed;

        /// <summary>
        /// The feet were put somewhere without walking there (ladder, respawn, teleport, out of an obstacle): the VR rig
        /// moves its origin along, facing <see cref="Yaw"/>.
        /// </summary>
        public event Action? Placed;

        /// <summary>True if a teleport to (x, z) works: on the ground, inside the section and clear of obstacles. It says nothing about zones.</summary>
        public bool CanTeleport(double x, double z) => !Climbing && Mover.IsFree(x, z);

        /// <summary>The action of the last E or X press, if any.</summary>
        public GameAction? LastAction { get; private set; }

        /// <summary>
        /// One physics frame: the buttons pressed, the look, the movement, then <c>Game.Update</c> with the feet and
        /// <c>bumped</c>. <paramref name="aimed"/> is what the aim ray hits (its <see cref="Hit"/>), or null;
        /// <paramref name="aimedScreen"/> is true when it is the kiosk's SCADA screen.
        /// </summary>
        public UpdateResult Step(ActionFrame input, double dt, Hit? aimed, bool aimedScreen = false)
        {
            dt = Math.Max(0, Math.Min(dt, PlayerMotion.MaxStepSeconds));
            // A play key acts only if play ran before this frame's UI keys: E that closes the SCADA view must not
            // open it again, and Esc that closes the pause screen must not also act in the world.
            var wasRunning = Running;
            UiKeys(input);
            var running = wasRunning && Running;
            var frozen = Game.Dying && !Game.Finished; // the electrocution sequence (controls.js frozen)
            if (input.ToggleView && running)
            {
                View = ThirdPersonCamera.Next(View, AllowThirdPerson);
                ViewToggled?.Invoke(View);
            }
            TurnedByStick = (0, 0);
            if (running && !frozen)
            {
                Buttons(input, aimed, aimedScreen);
                Turn(input.Pointer.X, input.Pointer.Y);
                var stick = input.Stick;
                if (stick.X != 0 || stick.Y != 0)
                {
                    var (yaw, pitch) = (Yaw, Pitch);
                    (Yaw, Pitch) = PlayerMotion.Look(Yaw, Pitch, stick.X, stick.Y, false, dt);
                    TurnedByStick = (Math.IEEERemainder(Yaw - yaw, 2 * Math.PI), Pitch - pitch);
                }
            }
            Speed = 0;
            if (!running)
            {
                _heldForward = _heldStrafe = true; // a dialog is open, whichever it is
            }
            else if (!frozen)
            {
                _heldForward &= input.Forward != 0;
                _heldStrafe &= input.Strafe != 0;
            }
            // Game.Paused: from a station's last step to the next one (the summary opens 0.9 s after it) nobody walks.
            if (running && !frozen && !Climbing && !Game.Paused)
            {
                _forward = Smooth.Ramp(_forward, _heldForward ? 0 : input.Forward, dt);
                _strafe = Smooth.Ramp(_strafe, _heldStrafe ? 0 : input.Strafe, dt);
                var (dx, dz) = PlayerMotion.Step(_forward, _strafe, Yaw, input.Run, dt);
                var moved = Mover.Move(dx + input.Body.X, dz + input.Body.Z);
                Speed = dt > 0 ? moved / dt : 0;
                if (input.Teleport is { } spot && CanTeleport(spot.X, spot.Z))
                {
                    Mover.Move(0, 0); // clears Bumped: that was at the old spot
                    (Mover.X, Mover.Z) = spot;
                    Speed = 0;
                    Placed?.Invoke();
                }
            }
            else
            {
                _forward = _strafe = 0;
                Mover.Move(0, 0); // clears Bumped
            }
            Last = Game.Update(running ? dt : 0, X, Z, running && Bumped); // a bump can be contact
            if (running)
            {
                Game.CheckEquip();
            }
            var paused = Paused;
            if (paused != _lastPaused)
            {
                _lastPaused = paused;
                PauseChanged?.Invoke(paused);
            }
            return Last;
        }

        /// <summary>
        /// Turns the view by a pointer movement in pixels, unless play is paused or the worker lies on the ground. The rig
        /// calls it for each drawn frame, between the physics frames.
        /// </summary>
        public void Turn(double x, double y)
        {
            if ((x != 0 || y != 0) && Running && !(Game.Dying && !Game.Finished))
            {
                (Yaw, Pitch) = PlayerMotion.Look(Yaw, Pitch, x, y, true, 0);
            }
        }

        /// <summary>
        /// The UI keys of this frame, before any play key: Esc, I, T and M always; E and 1-9 only while a dialog was
        /// already open (the SCADA view closes on E, a question takes 1-4), so they never act in the world then.
        /// </summary>
        private void UiKeys(ActionFrame input)
        {
            var blocked = Paused;
            if (input.Pause)
            {
                if (Blocks == null)
                {
                    _paused = !_paused;
                }
                UiKeyPressed?.Invoke(UiKey.Pause, 0);
            }
            if (input.Inventory)
            {
                UiKeyPressed?.Invoke(UiKey.Inventory, 0);
            }
            if (input.TaskPanel)
            {
                UiKeyPressed?.Invoke(UiKey.TaskPanel, 0);
            }
            if (input.Mute)
            {
                UiKeyPressed?.Invoke(UiKey.Mute, 0);
            }
            if (blocked && input.Interact)
            {
                UiKeyPressed?.Invoke(UiKey.Interact, 0);
            }
            if (blocked && input.Slot is { } number)
            {
                UiKeyPressed?.Invoke(UiKey.Number, number);
            }
        }

        private void Buttons(ActionFrame input, Hit? aimed, bool aimedScreen)
        {
            if (input.Slot is { } slot)
            {
                Game.SelectSlot(slot);
            }
            if (input.NextTool)
            {
                Game.NextTool();
            }
            if (input.Cycle != 0)
            {
                Game.CycleTool(input.Cycle);
            }
            if (input.Interact && aimedScreen)
            {
                ScadaRequested?.Invoke(); // main.js: E on the kiosk screen opens the SCADA view
            }
            else if (input.Interact)
            {
                LastAction = Game.InteractWith(aimed, X, Z);
            }
            if (input.UseTool)
            {
                LastAction = Game.UseHeldTool(aimed, X, Z);
            }
            if (input.ClimbDown)
            {
                Game.ClimbDown(X, Z); // off the ladder (no-op on the ground)
            }
        }

        private bool Safe(double x, double z) =>
            Game.VerdictAt(x, z) is not (Verdict.ViolationNoPpe or Verdict.ViolationLiveZone);
    }
}
