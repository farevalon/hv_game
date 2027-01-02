#nullable enable

namespace HvGame.Ui
{
    /// <summary>The texts only a headset shows (T-306); those it shares with the desktop go through <see cref="Wording"/>.</summary>
    public static class HeadsetText
    {
        /// <summary>Above the tools on the left hand's board, and with none.</summary>
        public const string Tools = "Tools: point at one and press the trigger", NoTools = "No tools: press X and take some";

        /// <summary>The heading of the options.</summary>
        public const string Options = "Graphics, sound, guide, flashing, turning and vibration";

        /// <summary>The angle of a snap turn, before and after its number.</summary>
        public const string Turn = "Right stick turns you by {0}°";

        /// <summary>The vignette.</summary>
        public const string DarkEdges = "Dark edges while turning, against motion sickness";

        /// <summary>The vibration of the controllers.</summary>
        public const string Vibration = "Controllers vibrate for tools, warnings, mistakes and accidents";

        /// <summary>The seed's buttons beside the digits.</summary>
        public const string Delete = "Delete", Random = "Random";

        /// <summary>At the top of the start board, before anything is played (T-558).</summary>
        public const string FlashingLight = "Flashing light: do not play if it has ever made you unwell or you have ever had a seizure.";

        /// <summary>On the start board while a controller sleeps or is out of sight: without the right one there is no ray.</summary>
        public const string NoHands = "Pick up both controllers.";

        /// <summary>The game cannot start.</summary>
        public const string Failed = "The game cannot start", FailedHelp = "Quit the app and start it again. If this comes back, install it again.";
    }

    /// <summary>
    /// The seed typed with buttons, as there is no keyboard: the first digit replaces the shown seed, the others are added.
    /// Pure; <see cref="StartModel.ParseSeed"/> judges the result.
    /// </summary>
    public sealed class SeedEntry
    {
        /// <summary>The digits of the largest seed.</summary>
        public const int MostDigits = 10;

        private bool _typing;

        /// <summary>Starts with the seed of the run.</summary>
        public SeedEntry(string text)
        {
            Text = text;
        }

        /// <summary>What the field shows.</summary>
        public string Text { get; private set; }

        /// <summary>Adds <paramref name="digit"/> (0-9).</summary>
        public string Add(int digit)
        {
            if (!_typing || Text == "0")
            {
                Text = "";
            }
            _typing = true;
            return Text = Text.Length < MostDigits ? Text + digit.ToString(System.Globalization.CultureInfo.InvariantCulture) : Text;
        }

        /// <summary>Takes the last digit away.</summary>
        public string Delete()
        {
            _typing = true;
            return Text = Text.Length > 0 ? Text.Substring(0, Text.Length - 1) : "";
        }
    }
}
