#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace HvGame.Rules
{
    // The weather of a run (T-433): the question that comes first at a station whose work may not be done now, and the
    // line of advice. Without a weather nothing changes. Zone distances never depend on it.
    public sealed partial class Game
    {
        /// <summary>The run's weather (<see cref="Selection.RunWeather"/>), or null in a version that shows none.</summary>
        public Weather? Weather { get; }

        /// <summary>Weather questions of the whole run: each adds a step's time to the route clock.</summary>
        public int WeatherQuestions { get; }

        /// <summary>Route indices of the stations that got a weather question.</summary>
        public HashSet<int> WeatherAsked { get; } = new HashSet<int>();

        /// <summary>Route indices of the stations where the rain, snow or ash stopped after the question.</summary>
        public HashSet<int> WeatherStoppedAt { get; } = new HashSet<int>();

        /// <summary>True at a station where the rain, snow or ash fall has stopped; at the next station it is back.</summary>
        public bool WeatherStopped => WeatherStoppedAt.Contains(CaseIndex);

        /// <summary>
        /// The weather's line of advice here ("" without a weather): the message that it stopped, the current case's
        /// own line, or the one for the whole run.
        /// </summary>
        public string WeatherAdvice
        {
            get
            {
                if (Weather == null)
                {
                    return "";
                }
                if (WeatherStopped)
                {
                    return Weather.StopText!;
                }
                if (StormActive)
                {
                    return Weather.Storm!.GoText;
                }
                if (StormPhase == "passed")
                {
                    return Weather.Storm!.PassedAdvice;
                }
                var kase = Kase;
                return Started && kase != null && Weather.Cases.TryGetValue(kase.Id, out var change) && change.Advice != null
                    ? change.Advice
                    : Weather.Advice;
            }
        }

        /// <summary>The case with the wording of single steps that fits the weather; the same object without changes
        /// (game.js <c>caseInWeather</c>).</summary>
        public static Case CaseInWeather(Case kase, Weather? weather)
        {
            if (weather == null || !weather.Cases.TryGetValue(kase.Id, out var change) || change.Steps.Count == 0)
            {
                return kase;
            }
            return kase.WithSteps(kase.Steps
                .Select(step => change.Steps.TryGetValue(step.Id, out var texts) ? step.WithTexts(texts) : step)
                .ToList());
        }

        /// <summary>The question the weather asks first at the station of a case, or null (game.js <c>weatherQuestion</c>).</summary>
        public static ChooseStep? WeatherQuestion(Case kase, Weather? weather) =>
            weather?.Questions.FirstOrDefault(q => q.Cases.Contains(kase.Id))?.Step;

        /// <summary>
        /// Called when a station becomes the current one: if its work may not be done in this weather, the weather
        /// question becomes its first step (at most <c>questions_per_run</c> times in a run, at the first stations played).
        /// </summary>
        private void AskAboutWeather()
        {
            var kase = Kase;
            var question = kase != null && !InEmergency ? WeatherQuestion(kase, Weather) : null;
            if (question == null || WeatherAsked.Count >= WeatherQuestions)
            {
                return;
            }
            WeatherAsked.Add(CaseIndex);
            _route[CaseIndex] = kase!.WithSteps(kase.Steps.Prepend(question).ToList());
        }

        /// <summary>Free order: the player leaves the current station before its first step: a question it got goes away
        /// again, so that the one question of a hot day is asked at the station that is really played.</summary>
        private void WithdrawWeatherQuestion()
        {
            if (Started && WeatherAsked.Remove(CaseIndex))
            {
                _route[CaseIndex] = Kase!.WithSteps(Kase.Steps.Skip(1).ToList());
            }
        }

        /// <summary>The weather question is answered: the player waited, so the rain, snow or ash stops here (event
        /// <c>weatherStopped</c> with the route index). Heat and haze do not stop.</summary>
        private void StopWeather()
        {
            if (Weather!.StopText == null)
            {
                return;
            }
            WeatherStoppedAt.Add(CaseIndex);
            Emit("weatherStopped", CaseIndex);
            Say(Weather.StopText, "success", 6);
        }
    }
}
