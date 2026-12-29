#nullable enable

using HvGame.Rules;

namespace HvGame.SceneData
{
    /// <summary>
    /// Where the film of volcanic ash lies on the equipment (T-456, docs/weather.md): everywhere except at the station being worked on. A station
    /// that the weather's question belongs to stays gray until the question is answered; then no more ash falls there and everything is
    /// cleaned, as the rules' text says. A cleaned station stays clean. No rule depends on it. Version 3's class of the same name. Pure.
    /// </summary>
    public static class AshPlan
    {
        /// <summary>How much of what looks up the film hides: under 1 mm, the paint shows through.</summary>
        public const double EquipmentHides = 0.85;

        /// <summary>Below this height is ground, not equipment, metres (marks and lines on it stay clear).</summary>
        public const double LowestM = 0.05;

        /// <summary>The film goes in this time, seconds.</summary>
        public const double WipeS = 3;

        /// <summary>The first station of the run with a question about <paramref name="game"/>'s weather, or null: which one is known before anybody goes there.</summary>
        public static int? FirstAsked(Game game)
        {
            for (var i = 0; i < game.Cases.Count; i++)
            {
                if (game.Cases[i] is not Emergency && Game.WeatherQuestion(game.Cases[i], game.Weather) != null)
                {
                    return i;
                }
            }
            return null;
        }

        /// <summary>True if station <paramref name="index"/> of the route is clean now.</summary>
        public static bool Clean(Game game, int index)
        {
            if (game.WeatherStoppedAt.Contains(index) || game.Passed(index))
            {
                return true;
            }
            return game.Started && !game.Finished && index == game.CaseIndex && !game.WeatherAsked.Contains(index);
        }
    }
}
