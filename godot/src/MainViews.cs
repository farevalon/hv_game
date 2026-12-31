#nullable enable

using System;
using System.Linq;
using Godot;

namespace HvGame
{
    /// <summary>CI's extra pictures of the looks of T-372 (<c>--screenshot</c> with <c>--look-views</c> or <c>--fall-views</c>) T-378 (<c>--burn-views</c>) T-386 (<c>--connection-views</c>) and T-444 (<c>--heat-views</c>).</summary>
    public partial class Main
    {
        /// <summary>
        /// With <c>--look-views</c>, from a camera of its own and without the UI: the worker with equipment and tool
        /// (<c>-worker-front.png</c>, <c>-worker-side.png</c>, <c>-worker-face.png</c>, <c>-worker-back.png</c>, <c>-worker-hand.png</c>), the view model (<c>-first-person.png</c>, <c>-tool-*.png</c>, in the middle of a change <c>-tool-change.png</c> and <c>-tool-change-third.png</c>), the kiosk in the
        /// emergency (<c>-kiosk.png</c>, <c>-kiosk-smoke.png</c>), its full view (<c>-scada.png</c>) and C10's casualty (<c>-casualty-*.png</c>).
        /// </summary>
        private async System.Threading.Tasks.Task LookViews(string file, Run.WorldRoot world,
            Func<int, System.Threading.Tasks.Task> frames)
        {
            var (game, actions) = (world.Run.Game, world.Actions);
            var player = GetViewport().GetCamera3D();
            var camera = HvGame.World.HeatView.Leave(new Camera3D { Fov = 50 });
            AddChild(camera);
            async System.Threading.Tasks.Task Look(Vector3 from, Vector3 to, string name)
            {
                camera.LookAtFromPosition(from, to);
                camera.MakeCurrent();
                Ui.Visible = false;
                await frames(5);
                Save(file.Replace(".png", $"-{name}.png"));
                Ui.Visible = true;
                player.MakeCurrent();
            }
            var held = game.Held;
            var shown = new[] { "hv_detector", "co2_extinguisher", "thermal_camera" }; // T-393
            var worn = new[] { "helmet", "face_shield", "gloves_class0", "arc_suit", "lv_tester" }.Concat(shown).Where(i => !game.Equipped.Contains(i)).ToList();
            foreach (var item in worn)
            {
                game.Equipped.Add(item);
            }
            var rig = world.Rig;
            async System.Threading.Tasks.Task Hold(string tool)
            {
                game.Held = tool;
                do
                {
                    await frames(3);
                }
                while (rig.Swap.Shown != tool || rig.Swap.Low > 0); // the hand is up again
            }
            // The new tool on its way up, in slow motion.
            async System.Threading.Tasks.Task Change(string tool, string name)
            {
                Engine.TimeScale = 0.05;
                game.Held = tool;
                while (rig.Swap.Shown != tool || rig.Swap.Low > 0.45)
                {
                    await frames(1);
                }
                Save(file.Replace(".png", $"-{name}.png"));
                Engine.TimeScale = 1;
            }
            await Hold("lv_tester");
            Vector3 Beside(float x, float y, float z) => rig.ToGlobal(new Vector3(x, y, z));
            await Look(Beside(0.5f, 1.5f, -2.4f), Beside(0, 1, 0), "worker-front");
            await Look(Beside(2.4f, 1.3f, -0.4f), Beside(0, 1, 0), "worker-side");
            game.Equipped.Remove("face_shield"); // the face and the hands from close up
            await Look(Beside(0.3f, 1.6f, -1.0f), Beside(0, 1.55f, -0.1f), "worker-face");
            game.Equipped.Remove("helmet"); // T-480: plain skin on the neck
            await Look(Beside(0.3f, 1.62f, 1.0f), Beside(0, 1.55f, 0.05f), "worker-back");
            game.Equipped.Add("helmet");
            await Look(Beside(0.75f, 1.35f, -0.95f), Beside(0.15f, 1.05f, -0.3f), "worker-hand");
            game.Equipped.Add("face_shield");
            actions.View = Player.ViewMode.First;
            await frames(10);
            Save(file.Replace(".png", "-first-person.png"));
            Ui.Visible = false;
            foreach (var tool in shown)
            {
                await Hold(tool);
                Save(file.Replace(".png", $"-tool-{tool}.png"));
            }
            await Change("lv_tester", "tool-change");
            actions.View = Player.ViewMode.Third;
            await Hold("lv_tester");
            await Change("hv_detector", "tool-change-third");
            Ui.Visible = true;
            foreach (var item in worn)
            {
                game.Equipped.Remove(item);
            }
            game.Held = held;

            if (world.Effects.Kiosk is { } display && world.Stations[game.EmergencyIndex] is { } kiosk)
            {
                display.Bright = () => true; // the lamp glows steadily, so the picture never catches it dark
                display.Alarm = true;
                while (!display.LampLit)
                {
                    await frames(1);
                }
                var root = kiosk.Root;
                await Look(root.ToGlobal(new Vector3(0.2f, 1.7f, 2.2f)), root.ToGlobal(new Vector3(0.2f, 1.5f, -0.2f)), "kiosk");
                display.Alarm = false;
                kiosk.SetEmergencySmoke(true); // T-528: soft puffs
                await ToSignal(GetTree().CreateTimer(4), SceneTreeTimer.SignalName.Timeout);
                await Look(root.ToGlobal(new Vector3(-1.6f, 1.7f, 2.6f)), root.ToGlobal(new Vector3(-2.3f, 2.2f, -0.1f)), "kiosk-smoke");
                kiosk.SetEmergencySmoke(false);
                Ui.OpenScada();
                await frames(10);
                Save(file.Replace(".png", "-scada.png"));
                Ui.Command(Player.UiKey.Pause); // closes it
                await frames(5);
            }
            foreach (var built in world.Stations.Where(s => s?.Casualty != null).Select(s => s!))
            {
                Vector3 At(float x, float y, float z) => built.Root.ToGlobal(new Vector3(x, y, z));
                await Look(At(2.0f, 1.7f, 1.6f), At(0, 1.1f, 0.3f), "casualty-stuck");
                await Look(At(0.3f, 1.65f, 1.6f), At(0, 1.5f, 0.3f), "casualty-back");
                await Look(At(0.9f, 1.75f, 0.6f), At(0.15f, 1.5f, -0.1f), "casualty-fist");
                foreach (var (target, name) in new[] { ("isolator", "down"), ("victim", "airway"), ("victim", "recovery") })
                {
                    built.Show(built.Plan.ApplyEffect(target));
                    await ToSignal(GetTree().CreateTimer(1.2), SceneTreeTimer.SignalName.Timeout);
                    await Look(At(1.9f, 1.5f, 2.4f), At(0, 0.2f, 0.9f), $"casualty-{name}");
                }
            }
            // T-380: the lines and the land outside the fence: out of the gate, along the line over the portal, from a station.
            var half = (float)world.Run.Site.Half;
            var start = world.Run.Spawn;
            await Look(new Vector3((float)start.X - 1.5f, 1.7f, half - 3), new Vector3((float)start.X - 8, 4, half + 30), "gate-out");
            await Look(new Vector3(-2.2f, 1.7f, 6), new Vector3(0.8f, 5.2f, -8), "portal");
            var slot = world.Run.Game.Pool.Layout.Slots[^1];
            await Look(new Vector3((float)slot.X - 4, 1.7f, (float)slot.Z - 3.2f), new Vector3((float)slot.X + 1.5f, 1.3f, (float)slot.Z - 0.8f), "surroundings-station");
            camera.QueueFree();
        }

        /// <summary>
        /// With <c>--volcano-view</c> (T-451): the volcano behind the towers from the start (<c>-volcano.png</c>), its crater
        /// through a longer lens, in an eruption with the fountain (<c>-volcano-near.png</c>), and wet, snowy or ashy ground from close up (<c>-ground.png</c>); in an ash fall also the equipment and the worker's mask, in snow the equipment, in extreme heat the shimmering air.
        /// </summary>
        private async System.Threading.Tasks.Task VolcanoView(string file, Run.WorldRoot world,
            Func<int, System.Threading.Tasks.Task> frames)
        {
            var player = GetViewport().GetCamera3D();
            var camera = HvGame.World.HeatView.Leave(new Camera3D());
            AddChild(camera);
            camera.MakeCurrent();
            Ui.Visible = false;
            world.Volcano._Process(16); // an eruption's fountain plays
            static Vector3 At(double right, double y)
            {
                var (x, height, z) = HvGame.World.Volcano.At(right, y);
                return new Vector3((float)x, (float)height, (float)z);
            }
            var start = world.Run.Spawn;
            var eye = new Vector3((float)start.X, 1.7f, (float)start.Z);
            var views = new System.Collections.Generic.List<(string, Vector3, Vector3, float)>
            {
                ("volcano", eye, At(10, 38), 60f), ("volcano-near", eye, At(8, 55), 24f), ("ground", new Vector3(-3.2f, 1.7f, 5.5f), new Vector3(-5.2f, 0, 3.6f), 60f),
            };
            if (world.Look.Snow > 0) // T-459: tops, beams, fence rails and signs; the warm transformer, insulators and live parts stay bare
            {
                views.Add(("snow-tops", new Vector3(-2.6f, 3.4f, 4.2f), new Vector3(0, 1.6f, 0), 60f));
                views.Add(("snow-portal", new Vector3(3.6f, 6.4f, -5.2f), new Vector3(0, 4.4f, -1.4f), 50f));
                views.Add(("snow-gate", new Vector3(eye.X + 1.6f, 2.3f, eye.Z - 3.2f), new Vector3(eye.X - 0.6f, 1.7f, eye.Z + 1.2f), 55f));
                foreach (var kiosk in world.Stations.Where(b => b?.Plan.Case.Station == "control_room").Select(b => b!))
                {
                    views.Add(("snow-kiosk", kiosk.Root.ToGlobal(new Vector3(1.9f, 3.1f, 2.6f)), kiosk.Root.ToGlobal(new Vector3(0, 1.7f, 0)), 60f)); // dry under the canopy
                }
            }
            if (world.Shimmer != null) // T-459: over the length of the site, low; the next one without it, to compare
            {
                var low = (new Vector3(eye.X, 1.7f, eye.Z - 1), new Vector3(-6, 0.3f, -14));
                views.Add(("shimmer", low.Item1, low.Item2, 30f));
                views.Add(("shimmer-off", low.Item1, low.Item2, 30f));
            }
            if (world.Look.Ash > 0) // T-456: the film on the transformer's top and foot, and the mask and goggles from the front
            {
                var face = world.Rig.Worker.BoneAt("Head", 1.6f);
                var ahead = -world.Rig.GlobalBasis.Z.Normalized();
                views.Add(("ash-tops", new Vector3(-2.6f, 3.4f, 4.2f), new Vector3(0, 1.6f, 0), 60f));
                views.Add(("ash-worker", face + 0.95f * ahead + new Vector3(0.35f, 0.1f, 0), face + new Vector3(0, 0.03f, 0), 40f));
            }
            foreach (var (name, from, to, fov) in views)
            {
                camera.Fov = fov;
                camera.LookAtFromPosition(from, to);
                if (world.Shimmer != null)
                {
                    world.Shimmer.Enabled = name != "shimmer-off";
                }
                await frames(5);
                Save(file.Replace(".png", $"-{name}.png"));
            }
            if (world.Shimmer != null)
            {
                world.Shimmer.Enabled = true;
            }
            if (world.Film != null)
            {
                await CoveredStation(file, world, camera, frames, world.Look.Ash > 0 ? "ash" : "snow");
            }
            Ui.Visible = true;
            player.MakeCurrent();
            camera.QueueFree();
        }

        /// <summary>
        /// The first station with a question while ash or snow falls (<c>-ash-falls.png</c>, <c>-snow-falls.png</c>) and after the fall stopped and it was cleaned
        /// (<c>-ash-stopped.png</c>, <c>-snow-stopped.png</c>), T-456, T-459.
        /// </summary>
        private async System.Threading.Tasks.Task CoveredStation(string file, Run.WorldRoot world, Camera3D camera, Func<int, System.Threading.Tasks.Task> frames, string what)
        {
            var game = world.Run.Game;
            if (HvGame.World.AshPlan.FirstAsked(game) is not { } asked)
            {
                GD.Print("[Screenshot] no station of this run has a question about this weather: no pictures of one");
                return;
            }
            var now = game.CaseIndex;
            var approach = world.Run.RouteStations[asked]!.Approach;
            var length = Math.Sqrt(approach.X * approach.X + approach.Z * approach.Z);
            var (x, z) = (approach.X / length, approach.Z / length); // away from the middle, towards the station
            game.CaseIndex = asked;
            var added = game.WeatherAsked.Add(asked); // as the rules do when the station begins
            camera.Fov = 65;
            camera.LookAtFromPosition(new Vector3((float)(approach.X - 1.2 * x), 1.9f, (float)(approach.Z - 1.2 * z)), new Vector3((float)(approach.X + 3 * x), 1.1f, (float)(approach.Z + 3 * z)));
            await frames(5);
            Save(file.Replace(".png", $"-{what}-falls.png"));
            game.WeatherStoppedAt.Add(asked); // what the rules do on weatherStopped
            await Seconds(Math.Max(HvGame.World.Precipitation.FadeS, HvGame.World.AshPlan.WipeS) + 0.5);
            Save(file.Replace(".png", $"-{what}-stopped.png"));
            game.CaseIndex = now;
            if (added)
            {
                game.WeatherAsked.Remove(asked);
            }
        }

        /// <summary>
        /// With <c>--fall-views</c>: the electrocuted worker in slow motion (T-372): the arc without the full-view flash over
        /// it (<c>-shock.png</c>), the fall, the body on the ground, after the respawn, and the ground in first person; in a
        /// run with a ladder only the body fallen from it (<c>-fall-ladder.png</c>).
        /// </summary>
        private async System.Threading.Tasks.Task FallViews(string file, Run.WorldRoot world,
            Func<int, System.Threading.Tasks.Task> frames)
        {
            var (game, actions) = (world.Run.Game, world.Actions);
            async System.Threading.Tasks.Task At(double seconds, string name, bool ui = true)
            {
                Ui.Visible = ui;
                while (world.Rig.Struck.Elapsed is var t && t < seconds && (t >= 0 || game.Dying))
                {
                    await frames(1);
                }
                await frames(1);
                Save(file.Replace(".png", $"-{name}.png"));
                Ui.Visible = true;
            }
            async System.Threading.Tasks.Task Strike(HvGame.Rules.StationData station, double x, double z, double elevation)
            {
                game.Lives = HvGame.Rules.Game.MaxLives;
                (actions.Mover.X, actions.Mover.Z, game.Elevation) = (x, z, elevation);
                double Off(HvGame.Rules.LivePart p) =>
                    Math.Pow((p.Box.Min.X + p.Box.Max.X) / 2 - x, 2) + Math.Pow((p.Box.Min.Z + p.Box.Max.Z) / 2 - z, 2);
                var part = station.Live.OrderBy(Off).First();
                actions.Yaw = Player.PlayerMotion.YawTowards(x, z, (part.Box.Min.X + part.Box.Max.X) / 2, (part.Box.Min.Z + part.Box.Max.Z) / 2);
                actions.Pitch = -0.1;
                Engine.TimeScale = 0.1; // the slow software renderer must not skip a flash
                await frames(3);
                if (!game.Dying) // on a ladder the rules may have struck already
                {
                    game.Electrocute(part, game.Pool.Voltages[part.Voltage], x, z);
                }
                await frames(2);
            }
            async System.Threading.Tasks.Task Respawn()
            {
                Engine.TimeScale = 1;
                while (game.Dying)
                {
                    await frames(1);
                }
                await Seconds(0.8); // the black fades out
            }
            if (game.Stations.FirstOrDefault(s => s is { Live.Count: > 0, Stands.Count: > 0 }) is { } high)
            {
                // Only this one: the rest looks the same in every run, and CI's renderer needs a minute and a half for it.
                var stand = high.Stands!.Values.First();
                await Strike(high, stand.X, stand.Z, 1.5);
                Engine.TimeScale = 0.5;
                await At(1.8, "fall-ladder");
                await Respawn();
                return;
            }
            var station = game.Stations.First(s => s is { Live.Count: > 0 })!;
            await Strike(station, station.Approach.X, station.Approach.Z, 0);
            await At(0.02, "shock", ui: false);
            Engine.TimeScale = 0.3;
            await At(0.85, "falling");
            Engine.TimeScale = 0.5;
            await At(1.8, "fallen");
            await Respawn();
            Save(file.Replace(".png", "-respawned.png"));
            actions.View = Player.ViewMode.First;
            await Strike(station, station.Approach.X, station.Approach.Z, 0);
            Engine.TimeScale = 0.5;
            await At(1.8, "fallen-first-person");
            await Respawn();
            actions.View = Player.ViewMode.Third;
        }

        /// <summary>
        /// With <c>--burn-views</c>, in a run with C11 (T-378): in the heat (<c>-heat.png</c>), the clothes on fire
        /// (<c>-burning.png</c>), the roll (<c>-rolling.png</c>), on the ground with the flames out (<c>-burn-out.png</c>) and
        /// burning in first person (<c>-burning-first-person.png</c>).
        /// </summary>
        private async System.Threading.Tasks.Task BurnViews(string file, Run.WorldRoot world,
            Func<int, System.Threading.Tasks.Task> frames)
        {
            var (game, actions) = (world.Run.Game, world.Actions);
            var plan = world.Run.RouteStations.First(p => p?.Fire ?? false)!;
            var box = plan.Data().Fire!.Box;
            var fire = new Vector2((float)(box.Min.X + box.Max.X) / 2, (float)(box.Min.Z + box.Max.Z) / 2);
            var towards = (new Vector2((float)plan.Approach.X, (float)plan.Approach.Z) - fire).Normalized();
            var limits = game.Pool.Fire!;
            void Stand(double distance)
            {
                // The nearest place in front of the flames whose body surface is at least this far from them.
                var at = fire;
                while (HvGame.Rules.Zones.DistanceToBox(at.X, at.Y, (box.Min.X, box.Min.Y, box.Min.Z), (box.Max.X, box.Max.Y, box.Max.Z)) < distance)
                {
                    at += towards * 0.02f;
                }
                (actions.Mover.X, actions.Mover.Z) = (at.X, at.Y);
                actions.Yaw = Player.PlayerMotion.YawTowards(at.X, at.Y, fire.X, fire.Y);
                actions.Pitch = -0.25;
            }
            async System.Threading.Tasks.Task At(double seconds, string name)
            {
                while (world.Rig.Struck.Elapsed is var t && t < seconds && (t >= 0 || game.Dying))
                {
                    await frames(1);
                }
                await frames(1);
                Save(file.Replace(".png", $"-{name}.png"));
            }
            async System.Threading.Tasks.Task Burn()
            {
                Engine.TimeScale = 0.2; // the slow software renderer must not skip the start
                Stand(limits.BurnM / 2);
                for (var i = 0; i < 60 && !game.Dying; i++)
                {
                    await frames(1);
                }
            }
            async System.Threading.Tasks.Task Respawn()
            {
                Engine.TimeScale = 1;
                while (game.Dying)
                {
                    await frames(1);
                }
            }
            Stand((limits.BurnM + limits.HeatM) / 2);
            await Seconds(0.6);
            Save(file.Replace(".png", "-heat.png"));
            await Burn();
            await At(0.35, "burning");
            await At(1.5, "rolling");
            await At(Run.BurnLook.RolledAt + 0.05, "burn-out");
            await Respawn();
            actions.View = Player.ViewMode.First;
            await Burn();
            await At(1.0, "burning-first-person");
            await Respawn();
            actions.View = Player.ViewMode.Third;
        }

        /// <summary>
        /// With <c>--connection-views</c> (T-386), how the switches and cables of the run's stations hang together:
        /// <c>-connect-C07.png</c>, C12's also from behind (<c>-back</c>), C02's also opened (<c>-open</c>).
        /// </summary>
        private async System.Threading.Tasks.Task ConnectionViews(string file, Run.WorldRoot world, Func<int, System.Threading.Tasks.Task> frames)
        {
            var player = GetViewport().GetCamera3D();
            var camera = HvGame.World.HeatView.Leave(new Camera3D { Fov = 55 });
            AddChild(camera);
            Ui.Visible = false;
            camera.MakeCurrent();
            foreach (var station in world.Stations.OfType<Stations.BuiltStation>().Where(s => s.Plan.Case.Id is "C02" or "C07" or "C10" or "C12"))
            {
                var id = station.Plan.Case.Id;
                async System.Threading.Tasks.Task Look(Vector3 from, Vector3 to, string name)
                {
                    camera.LookAtFromPosition(station.Root.ToGlobal(from), station.Root.ToGlobal(to));
                    await frames(5);
                    Save(file.Replace(".png", $"-connect-{name}.png"));
                }
                if (id == "C10")
                {
                    await Look(new Vector3(-0.8f, 1.7f, 4), new Vector3(-1, 1.4f, 0), id);
                    continue;
                }
                await Look(new Vector3(1.6f, 1.7f, 3.4f), new Vector3(0, 2.2f, 0), id);
                if (id == "C12")
                {
                    await Look(new Vector3(-1.9f, 1.7f, -2.1f), new Vector3(0.2f, 2.9f, -0.4f), "C12-back");
                }
                if (id == "C02")
                {
                    station.Show(station.Plan.ApplyEffect("handle"));
                    await Look(new Vector3(1.6f, 1.7f, 3.4f), new Vector3(0, 2.2f, 0), "C02-open");
                }
            }
            player.MakeCurrent();
            camera.QueueFree();
            Ui.Visible = true;
        }

        /// <summary>
        /// With <c>--heat-views</c> (T-444), the thermographic camera's picture alone: each station of the run (<c>-heat-C01.png</c>), the
        /// transformer (<c>-heat-transformer.png</c>), the same during the oil alarm (<c>-heat-alarm.png</c>) and the land with the lines (<c>-heat-land.png</c>);
        /// then the whole screen with the camera in hand at the first station and at the transformer (<c>-heat-screen.png</c>, <c>-heat-screen-transformer.png</c>).
        /// </summary>
        private async System.Threading.Tasks.Task HeatViews(string file, Run.WorldRoot world, Func<int, System.Threading.Tasks.Task> frames)
        {
            const string tool = HvGame.Ui.ViewfinderModel.Tool;
            var (game, actions, heat) = (world.Run.Game, world.Actions, world.Heat);
            async System.Threading.Tasks.Task Shot(Vector3 from, Vector3 to, string name)
            {
                for (var i = 0; i < 3; i++)
                {
                    heat.Look(new Transform3D(Basis.LookingAt(to - from, Vector3.Up), from), 70, 16.0 / 9, null);
                    await frames(1);
                }
                var path = file.Replace(".png", $"-heat-{name}.png");
                using var image = heat.Picture!.GetImage();
                GD.Print($"[Screenshot] {path}: {image.SavePng(path)}");
            }
            foreach (var station in world.Stations.OfType<Stations.BuiltStation>())
            {
                await Shot(station.Root.ToGlobal(new Vector3(0.7f, 1.7f, 3.4f)), station.Root.ToGlobal(new Vector3(0, 1.4f, 0)), station.Plan.Case.Id);
            }
            var tank = world.Run.Site.Tank;
            var eye = new Vector3((float)tank.X + 2.4f, 1.7f, (float)(tank.Z + tank.D / 2) + 3.6f);
            var middle = new Vector3((float)tank.X, 1.5f, (float)tank.Z);
            await Shot(eye, middle, "transformer");
            heat.Overheated = true;
            await Seconds(3.2);
            await Shot(eye, middle, "alarm");
            heat.Overheated = false;
            await Seconds(3.2);
            var start = world.Run.Spawn;
            await Shot(new Vector3((float)start.X, 1.7f, (float)start.Z), new Vector3(-6, 7, -30), "land");
            var (held, view, had) = (game.Held, actions.View, game.Equipped.Contains(tool));
            game.Equipped.Add(tool);
            game.Held = tool;
            actions.PlaceAt(world.Run.RouteStations.First(p => p != null)!);
            await Seconds(1.2);
            Save(file.Replace(".png", "-heat-screen.png"));
            (actions.Mover.X, actions.Mover.Z) = (eye.X, eye.Z);
            actions.Yaw = Player.PlayerMotion.YawTowards(eye.X, eye.Z, tank.X, tank.Z);
            actions.View = Player.ViewMode.First;
            await Seconds(1.2);
            Save(file.Replace(".png", "-heat-screen-transformer.png"));
            (game.Held, actions.View) = (held, view);
            if (!had)
            {
                game.Equipped.Remove(tool);
            }
        }

        /// <summary>Waits <paramref name="seconds"/> of game time and two frames, however slow the renderer is.</summary>
        private async System.Threading.Tasks.Task Seconds(double seconds)
        {
            await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
