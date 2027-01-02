#nullable enable

using HvGame.SceneData;

namespace HvGame.Game
{
    /// <summary>
    /// How a tool lies in the hand in a headset (T-529): where the desktop's first person holds it, but for the tools that would stand
    /// between the eyes and what the hand points at. There the whole tool has its real size at arm's length. Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public static class XrTools
    {
        /// <summary>The tool's offset along the ray's up and its turn about x.</summary>
        public static (double Y, double RotX) Pose(string id) => id switch
        {
            "insulating_cover" => (-0.21, 0.1), // held by its upper edge, it hangs below the ray
            "grp_ladder" or "aluminium_ladder" => (0, 0), // held by its upper rail
            "insulated_tools" => (0, -0.75), // the tip leans forwards, as the poles do
            _ => HandTools.ViewPose(id),
        };
    }
}
