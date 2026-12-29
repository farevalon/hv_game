#nullable enable

using System;
using Godot;
using HvGame.Rules;
using HvGame.Stations;
using HvGame.Ui;
using HvGame.World;

namespace HvGame.Run
{
    /// <summary>
    /// The kiosk's displays in the scene (main.js <c>refreshScada</c>, the alarm lamp): the SCADA diagram on the 1.4 × 0.6 m
    /// screen, drawn once into a texture when the rules' model or the blink changes (looked at four times a second), and
    /// the lamp that blinks red while the emergency runs, both on the one <see cref="AlarmBlink"/> clock.
    /// </summary>
    public partial class KioskDisplay : Node
    {
        /// <summary>The kiosk plan's part that blinks.</summary>
        public const string LampPart = "Alarm lamp";

        /// <summary>The alarm lamp's red (main.js <c>lampOn</c>).</summary>
        public const uint LampRed = DrawnParts.LampRed;

        private const double Interval = 0.25;
        private readonly SubViewport _viewport = new()
        {
            Name = "Screen",
            Size = new Vector2I(ScadaDrawing.ScreenWidth, ScadaDrawing.ScreenHeight),
            Disable3D = true,
            GuiDisableInput = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
        };

        private Game _game = null!;
        private MeshInstance3D? _lamp;
        private Material? _lampOff;
        private StandardMaterial3D _lampOn = null!;
        private double _next;
        private bool _bright;

        /// <summary>The picture on the screen.</summary>
        public ScadaDiagram Diagram { get; } = new() { Ink = hex => Materials.Displayed(Convert.ToUInt32(hex[1..], 16)) };

        /// <summary>The bright half of the blink (<see cref="UiRoot.AlarmBright"/>); steady without a UI.</summary>
        public Func<bool> Bright { get; set; } = () => true;

        /// <summary>True while the emergency's alarm runs.</summary>
        public bool Alarm { get; set; }

        /// <summary>True while the lamp is lit.</summary>
        public bool LampLit { get; private set; }

        /// <summary>The lit lamp's material.</summary>
        public Material LampOn => _lampOn;

        /// <summary>The unlit lamp's material, shared with all plain small parts.</summary>
        public Material? LampOff => _lampOff;

        /// <summary>How often the screen was drawn.</summary>
        public int Drawn { get; private set; }

        /// <summary>The displays of <paramref name="kiosk"/>, or null for a run without one.</summary>
        public static KioskDisplay? For(Game game, BuiltStation? kiosk)
        {
            if (kiosk == null || !kiosk.Parts.TryGetValue("SCADA screen", out var screen)
                || screen.GetNodeOrNull<MeshInstance3D>("Mesh") is not { } plane)
            {
                return null;
            }
            var display = new KioskDisplay
            {
                Name = "Kiosk display",
                ProcessPriority = 1, // after the UI, which moves the blink on: lamp and violation flash belong to one frame
                _game = game,
                _lampOn = LitLamp(),
            };
            display.Diagram.Size = display._viewport.Size;
            display._viewport.AddChild(display.Diagram);
            display.AddChild(display._viewport);
            plane.MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoTexture = display._viewport.GetTexture(),
            };
            if (kiosk.Parts.TryGetValue(LampPart, out var lamp))
            {
                display._lamp = lamp.GetNodeOrNull<MeshInstance3D>("Mesh");
                display._lampOff = display._lamp?.MaterialOverride;
            }
            game.On("emergency", _ => display.Alarm = true);
            game.On("outage", _ => display.Alarm = false);
            game.On("finished", _ => display.Alarm = false);
            game.On("caseDone", e => display.Alarm &= e.Args[0] is not Emergency);
            return display;
        }

        /// <summary>Only the lens lights up; its housing stays as it is.</summary>
        private static StandardMaterial3D LitLamp() =>
            Materials.Shining(LampRed, (EquipmentDetails.Lens, 1), (EquipmentDetails.LensGroove, 0.7f)) ?? Materials.Unshaded(LampRed);

        /// <summary>Lets go of the shared material: a managed object may outlive its node.</summary>
        public override void _ExitTree() => (_lamp, _lampOff) = (null, null);

        public override void _Process(double delta)
        {
            var bright = Bright();
            var lit = Alarm && bright;
            if (lit != LampLit && _lamp != null)
            {
                _lamp.MaterialOverride = lit ? _lampOn : _lampOff;
            }
            LampLit = lit;
            _next -= delta;
            if (_next > 0 && bright == _bright)
            {
                return;
            }
            (_next, _bright) = (Interval, bright);
            if (Diagram.Show(Scada.Model(_game), bright, !_game.Started))
            {
                _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
                Drawn++;
            }
        }
    }
}
