#nullable enable

using System.Collections.Generic;

namespace HvGame.Ui
{
    /// <summary>The outline family of a pictogram: each is drawn by the Godot <c>PictogramView</c> in the 24 × 24 grid.</summary>
    public enum PictogramShape
    {
        /// <summary>The fallback box (icons.js <c>FALLBACK_ICON</c>).</summary>
        Unknown,

        /// <summary>A jacket or suit.</summary>
        Jacket,

        /// <summary>A hard hat.</summary>
        Helmet,

        /// <summary>A hard hat with a visor.</summary>
        FaceShield,

        /// <summary>A glove (with a cuff label).</summary>
        Glove,

        /// <summary>A safety boot.</summary>
        Boots,

        /// <summary>Hand tools (screwdriver and pliers).</summary>
        Tools,

        /// <summary>A two-pole tester or detector.</summary>
        Tester,

        /// <summary>A camera body with a lens.</summary>
        Camera,

        /// <summary>A padlock with a tag.</summary>
        Padlock,

        /// <summary>A link or a cover plate.</summary>
        Plate,

        /// <summary>An extinguisher.</summary>
        Extinguisher,

        /// <summary>A ladder.</summary>
        Ladder,

        /// <summary>A long handle (broom, tongs, tape).</summary>
        Pole,

        /// <summary>An earthing set (clamps on a cable).</summary>
        Earthing,
    }

    /// <summary>A pictogram: its shape, main and accent colours (keys of <see cref="Palette.Icon"/>) and a short mark.</summary>
    public readonly struct Pictogram
    {
        /// <summary>Create a pictogram.</summary>
        public Pictogram(PictogramShape shape, string main, string accent, string mark = "")
        {
            Shape = shape;
            Main = main;
            Accent = accent;
            Mark = mark;
        }

        /// <summary>The outline family.</summary>
        public PictogramShape Shape { get; }

        /// <summary>The main colour's key in <see cref="Palette.Icon"/>.</summary>
        public string Main { get; }

        /// <summary>The accent colour's key in <see cref="Palette.Icon"/>.</summary>
        public string Accent { get; }

        /// <summary>A short mark drawn on it ("0" on class 0 gloves), or "".</summary>
        public string Mark { get; }
    }

    /// <summary>
    /// The PPE and tool pictograms of the inventory (T-299): for every item of web/js/icons.js
    /// <c>ITEM_ICON_IDS</c> its shape family and the main and accent colours icons.js paints it with, so a card is
    /// recognisable by shape and colour, never by the text alone. A simplified port: icons.js's exact paths are a
    /// follow-up; an unknown id gets the fallback box, so a new pool item never breaks the panel. An unsuitable item
    /// gets icons.js's vermillion diagonal strike (the <c>zone-live</c> token). Pure.
    /// </summary>
    public static class Pictograms
    {
        /// <summary>icons.js <c>ITEM_ICON_IDS</c> → pictogram.</summary>
        public static readonly IReadOnlyDictionary<string, Pictogram> Items = new Dictionary<string, Pictogram>
        {
            ["arc_suit"] = new Pictogram(PictogramShape.Jacket, "orange", "yellow"),
            ["fleece_jacket"] = new Pictogram(PictogramShape.Jacket, "purple", "white"),
            ["face_shield"] = new Pictogram(PictogramShape.FaceShield, "yellow", "lightBlue"),
            ["gloves_class0"] = new Pictogram(PictogramShape.Glove, "yellow", "red", "0"),
            ["leather_gloves"] = new Pictogram(PictogramShape.Glove, "brown", "brownDark"),
            ["helmet"] = new Pictogram(PictogramShape.Helmet, "yellow", "yellow"),
            ["boots"] = new Pictogram(PictogramShape.Boots, "brown", "yellow"),
            ["insulated_tools"] = new Pictogram(PictogramShape.Tools, "steel", "red"),
            ["lv_tester"] = new Pictogram(PictogramShape.Tester, "steelDark", "yellow"),
            ["hv_detector"] = new Pictogram(PictogramShape.Tester, "orange", "white"),
            ["thermal_camera"] = new Pictogram(PictogramShape.Camera, "black", "orange"),
            ["padlock_tag"] = new Pictogram(PictogramShape.Padlock, "red", "white"),
            ["ct_shorting_link"] = new Pictogram(PictogramShape.Plate, "steel", "brass"),
            ["insulating_cover"] = new Pictogram(PictogramShape.Plate, "orange", "yellow"),
            ["voltage_pen"] = new Pictogram(PictogramShape.Pole, "yellow", "red"),
            ["co2_extinguisher"] = new Pictogram(PictogramShape.Extinguisher, "red", "black", "CO₂"),
            ["water_extinguisher"] = new Pictogram(PictogramShape.Extinguisher, "red", "blue"),
            ["metal_tape"] = new Pictogram(PictogramShape.Pole, "silver", "yellow"),
            ["earthing_set"] = new Pictogram(PictogramShape.Earthing, "green", "yellow"),
            ["grp_ladder"] = new Pictogram(PictogramShape.Ladder, "yellow", "yellow"),
            ["fuse_tongs"] = new Pictogram(PictogramShape.Pole, "orange", "red"),
            ["aluminium_ladder"] = new Pictogram(PictogramShape.Ladder, "silver", "silver"),
            ["wooden_broom"] = new Pictogram(PictogramShape.Pole, "brown", "brass"),
        };

        /// <summary>The fallback (icons.js <c>FALLBACK_ICON</c>).</summary>
        public static readonly Pictogram Fallback = new Pictogram(PictogramShape.Unknown, "steel", "steelDark", "?");

        /// <summary>The pictogram of item <paramref name="id"/>, or the fallback.</summary>
        public static Pictogram For(string? id) => id != null && Items.TryGetValue(id, out var p) ? p : Fallback;

        /// <summary>The strike over an unsuitable item: the live zone's vermillion (icons.js <c>STRIKE</c>).</summary>
        public const string StrikeToken = "zone-live";
    }
}
