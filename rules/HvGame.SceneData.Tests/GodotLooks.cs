#nullable enable

// Stand-ins for what version 3's linked classes name but these tests do not use (the looks of the box figure), and its conversion of colours.
namespace HvGame.World
{
    public sealed record Look;

    public static class SceneLight
    {
        public static (double R, double G, double B) Linear(uint rgb)
        {
            static double Of(uint v) => v <= 0.04045 * 255 ? v / 255.0 / 12.92 : System.Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
            return (Of((rgb >> 16) & 0xff), Of((rgb >> 8) & 0xff), Of(rgb & 0xff));
        }
    }
}

namespace HvGame.Stations
{
    using HvGame.World;

    public static class PoolLooks
    {
        public static readonly Look CasualtyVest = new(), CasualtyShirt = new(), CasualtyTrousers = new(), Skin = new(), Shoe = new();
    }
}
