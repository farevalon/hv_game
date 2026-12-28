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
    /// never reaches them. Pure (no Godot types), so tests drive it headless; <c>DesktopRig</c> (and later the XR rig)
    /// read the pose from it.
    /// </summary>
    public sealed class GameActions
    {
        private readonly RunPlan _run;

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
            run.EffectApplied += (_, _) => Mover.Obstacles = run.Obstacles(); // main.js updateObstacles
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
            });
            game.On("respawn", e =>
            {
                // main.js:402: back at the approach, out of any obstacle onto a safe spot, facing the station.
                (Mover.X, Mover.Z) = (e.Arg<double>(0), e.Arg<double>(1));
                Climbing = false;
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

        /// <summary>The camera mode.</summary>
        public ViewMode View { get; set; } = ViewMode.Third;

        /// <summary>False in VR: V cannot switch to third person.</summary>
        public bool AllowThirdPerson { get; set; } = true;

        /// <summary>On a ladder: movement locked, looking around allowed (controls.js <c>climbing</c>).</summary>
        public bool Climbing { get; private set; }

        /// <summary>Paused (Esc): the rules get dt = 0 and the player does not move (main.js <c>running</c>).</summary>
        public bool Paused { get; set; }

        /// <summary>Horizontal speed of the last frame, m/s (the worker's walk animation).</summary>
        public double Speed { get; private set; }

        /// <summary>True if an obstacle stopped the body in the last frame.</summary>
        public bool Bumped => Mover.Bumped;

        /// <summary>The last frame's rule result (nearest live part, verdict), or null before the first frame.</summary>
        public UpdateResult? Last { get; private set; }

        /// <summary>The inventory was asked for (I); the panel comes in PR 3.</summary>
        public event Action? InventoryRequested;

        /// <summary>The sound was muted or unmuted (M); sound comes in T-300.</summary>
        public event Action? MuteToggled;

        /// <summary>The task panel was swapped (T); the panel comes in PR 3.</summary>
        public event Action? TaskPanelToggled;

        /// <summary>Paused or resumed (Esc), with the new state.</summary>
        public event Action<bool>? PauseChanged;

        /// <summary>The player climbed (the station's ladder leans against the structure).</summary>
        public event Action<ClimbInfo>? Climbed;

        /// <summary>The action of the last E or X press, if any (minimal feedback until the panels of PR 3).</summary>
        public GameAction? LastAction { get; private set; }

        /// <summary>
        /// One physics frame: the buttons pressed, the look, the movement, then <c>Game.Update</c> with the feet and
        /// <c>bumped</c>. <paramref name="aimed"/> is what the aim ray hits (its <see cref="Hit"/>), or null.
        /// </summary>
        public UpdateResult Step(ActionFrame input, double dt, Hit? aimed)
        {
            dt = Math.Max(0, Math.Min(dt, PlayerMotion.MaxStepSeconds));
            if (input.Pause)
            {
                Paused = !Paused;
                PauseChanged?.Invoke(Paused);
            }
            var running = !Paused && !Game.Finished;
            var frozen = Game.Dying; // the electrocution sequence (controls.js frozen)
            if (input.ToggleView)
            {
                View = ThirdPersonCamera.Next(View, AllowThirdPerson);
            }
            if (running && !frozen)
            {
                Buttons(input, aimed);
                var pointer = input.Pointer;
                if (pointer.X != 0 || pointer.Y != 0)
                {
                    (Yaw, Pitch) = PlayerMotion.Look(Yaw, Pitch, pointer.X, pointer.Y, true, dt);
                }
                var stick = input.Stick;
                if (stick.X != 0 || stick.Y != 0)
                {
                    (Yaw, Pitch) = PlayerMotion.Look(Yaw, Pitch, stick.X, stick.Y, false, dt);
                }
            }
            Speed = 0;
            if (running && !frozen && !Climbing)
            {
                var (dx, dz) = PlayerMotion.Step(input.Forward, input.Strafe, Yaw, input.Run, dt);
                var moved = Mover.Move(dx, dz);
                Speed = dt > 0 ? moved / dt : 0;
            }
            else
            {
                Mover.Move(0, 0); // clears Bumped
            }
            Last = Game.Update(running ? dt : 0, X, Z, running && Bumped); // a bump can be contact
            if (running)
            {
                Game.CheckEquip();
            }
            return Last;
        }

        private void Buttons(ActionFrame input, Hit? aimed)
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
            if (input.Interact)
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
            if (input.Inventory)
            {
                InventoryRequested?.Invoke();
            }
            if (input.Mute)
            {
                MuteToggled?.Invoke();
            }
            if (input.TaskPanel)
            {
                TaskPanelToggled?.Invoke();
            }
        }

        private bool Safe(double x, double z) =>
            Game.VerdictAt(x, z) is not (Verdict.ViolationNoPpe or Verdict.ViolationLiveZone);
    }
}
