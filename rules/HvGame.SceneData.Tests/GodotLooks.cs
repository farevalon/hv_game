#nullable enable

// Stand-ins for what version 3's linked classes name but these tests do not use: the looks of the box figure.
namespace HvGame.World
{
    public sealed record Look;
}

namespace HvGame.Stations
{
    using HvGame.World;

    public static class PoolLooks
    {
        public static readonly Look CasualtyVest = new(), CasualtyShirt = new(), CasualtyTrousers = new(), Skin = new(), Shoe = new();
    }
}
