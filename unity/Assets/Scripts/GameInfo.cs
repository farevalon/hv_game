namespace HvGame.Game
{
    /// <summary>The Unity game assembly (scenes, input, rendering); the rules live in the HvGame.Rules package.</summary>
    public static class GameInfo
    {
        /// <summary>Assembly and asmdef name.</summary>
        public const string Name = "HvGame.Game";

        /// <summary>The first scene of every build: loads the pool and shows the start screen.</summary>
        public const string BootScene = "Boot";

        /// <summary>The scene Start loads, with the run handed over in <see cref="RunContext"/>.</summary>
        public const string GameScene = "Game";
    }
}
