#nullable enable

using System;
using HvGame.Audio;
using HvGame.Rules;
using HvGame.Ui;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Player
{
    /// <summary>The worker's mood in one run (T-470): when he is silent, his voice and his body, kept together. Pure.</summary>
    public sealed class MoodRun : IDisposable
    {
        private readonly RulesGame _game;

        /// <summary><paramref name="mood"/> (null: none) for the run <paramref name="game"/>; <paramref name="random"/> is never the run's seed.</summary>
        public MoodRun(RulesGame game, WorkerMood? mood, Random random)
        {
            _game = game;
            Calm = new MoodCalm(game);
            Voice = new MoodVoice(mood, game.Weather?.Id, random);
            Body = new MoodBody(mood, game.Weather?.Id, random);
            game.Emitted += Heard;
        }

        /// <summary>When the mood does not show.</summary>
        public MoodCalm Calm { get; }

        /// <summary>The humming or mumbling.</summary>
        public MoodVoice Voice { get; }

        /// <summary>Gestures and posture.</summary>
        public MoodBody Body { get; }

        /// <summary>The voice's part of a frame, with the feet at (<paramref name="x"/>, <paramref name="z"/>). In ash he speaks only with the dust mask on.</summary>
        public void Speak(double x, double z, bool dialog, double dt)
        {
            var hush = Calm.Now(x, z, dialog, dialog ? 0 : dt);
            Voice.Tick(dt, hush == Hush.None && Voice.Masked && !WorkerLook.MaskOn(_game.Equipped.Contains, true) ? Hush.Unmasked : hush);
            if (Voice.Began)
            {
                Body.Speaks();
            }
        }

        /// <summary>The body's part of a frame, see <see cref="MoodBody.Tick"/>; <paramref name="face"/>: see <see cref="WorkerLook.HandToFace"/>.</summary>
        public void Move(double x, double z, bool dialog, double dt, bool walks, double? stride, bool free, bool face) =>
            Body.Tick(dt, Calm.Now(x, z, dialog, 0), walks, stride, free, !_game.WeatherStopped, face);

        /// <summary>
        /// The worker's move when he has finished the current station of <paramref name="game"/>, or null for none. In extreme weather the mood
        /// <paramref name="run"/> decides: none at C10 and after an accident, a calm nod after an emergency. Without a mood he waves, but never beside the casualty.
        /// </summary>
        public static WorkerMove? AfterStation(RulesGame game, MoodRun? run)
        {
            if (run is not { Body.Shows: true })
            {
                return game.Kase?.Id == MoodCalm.CasualtyCase ? null : WorkerMove.ThumbsUp;
            }
            return run.Calm.Solemn ? null : game.InEmergency ? WorkerMove.Nod : run.Body.AfterStation;
        }

        private void Heard(GameEvent e)
        {
            if (e.Name is "electrocuted" or "burned" or "respawn")
            {
                Body.Reset();
            }
            else if (e.Name == "sound" && e.Args[0] is "violation")
            {
                Body.Mistake();
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            Calm.Dispose();
            _game.Emitted -= Heard;
        }
    }
}
