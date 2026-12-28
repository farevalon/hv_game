#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;

namespace HvGame.World
{
    /// <summary>
    /// The plain colours of small parts as cells of one little picture (T-395), so that screws, handles, lamps and plates of
    /// any colour and gloss are drawn together in one draw call. Pure (no Godot types); <see cref="Materials"/> shows it.
    /// </summary>
    public sealed class PaintBox
    {
        /// <summary>Cells along a side of the picture.</summary>
        public const int Side = 16;

        private readonly Dictionary<Look, int> _cells = new();

        /// <summary>Colours in use.</summary>
        public int Count => _cells.Count;

        /// <summary>Bare zinc: screws, hinges, plates.</summary>
        public static readonly Look Zinc = new(Surface.Plain, 0xaeb4b9);

        /// <summary>True for a look that a cell can show: one opaque colour that does not glow. Porcelain has a gloss of its own.</summary>
        public static bool Fits(Look look) => look.Surface == Surface.Plain && look.Alpha >= 1 && look.Emission == 0 && look != Look.Insulator;

        /// <summary>Roughness and metalness of a plain colour.</summary>
        public static (double Roughness, double Metallic) Gloss(Look look) =>
            look == Zinc ? (0.36, 0.55)
            : look == Look.Aluminium ? (0.42, 0.45)
            : look == EquipmentDetails.Glass || look == EquipmentDetails.Lens || look == EquipmentDetails.LensGroove ? (0.1, 0)
            : look == EquipmentDetails.Black ? (0.5, 0)
            : look == Look.Red || look == Look.Yellow || look == Look.Workwear ? (0.42, 0) // enamel and plastic
            : (0.8, 0);

        /// <summary>The cell of <paramref name="look"/>; false if it does not fit or the box is full. <paramref name="added"/>: new.</summary>
        public bool TryCell(Look look, out int cell, out bool added)
        {
            added = false;
            if (_cells.TryGetValue(look, out cell))
            {
                return true;
            }
            if (!Fits(look) || _cells.Count == Side * Side)
            {
                return false;
            }
            _cells[look] = cell = _cells.Count;
            return added = true;
        }

        /// <summary>The middle of a cell in the picture (0-1).</summary>
        public static Vector2 Uv(int cell) => new((cell % Side + 0.5f) / Side, (cell / Side + 0.5f) / Side);
    }
}
