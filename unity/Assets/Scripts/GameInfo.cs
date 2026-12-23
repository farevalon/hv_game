namespace HvGame.Game
{
    /// <summary>The Unity game assembly (scenes, input, rendering); the rules live in the HvGame.Rules package.</summary>
    public static class GameInfo
    {
        /// <summary>Assembly and asmdef name.</summary>
        public const string Name = "HvGame.Game";

        /// <summary>The first scene of every build (the only one in Build Settings for now).</summary>
        public const string BootScene = "Boot";
    }
}
