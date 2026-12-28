#nullable enable

using System;
using HvGame.Audio;
using HvGame.Run;

namespace HvGame.Ui
{
    /// <summary>What the full-view overlays show in one frame of the electrocution sequence.</summary>
    public readonly struct OverlayFrame
    {
        /// <summary>Create a frame.</summary>
        public OverlayFrame(double flash, bool reduced, double black, bool thud, double elapsed)
        {
            Flash = flash;
            Reduced = reduced;
            Black = black;
            Thud = thud;
            Elapsed = elapsed;
        }

        /// <summary>Opacity of the flash (0..1), from <see cref="FlashSchedule.Opacity"/>.</summary>
        public double Flash { get; }

        /// <summary>The steady red fade of "Reduce flashing" (else the white-blue strobe).</summary>
        public bool Reduced { get; }

        /// <summary>Opacity of the black death fade (0..1).</summary>
        public double Black { get; }

        /// <summary>The body hits the ground in this frame: play the thud once.</summary>
        public bool Thud { get; }

        /// <summary>Seconds into the sequence, or -1 outside it.</summary>
        public double Elapsed { get; }

        /// <summary>The flash's colour as "#RRGGBB" (<see cref="Palette.FlashStrobe"/> or the reduced token).</summary>
        public string FlashColour => Reduced ? Palette.Token(Palette.FlashReducedToken) : Palette.FlashStrobe;

        /// <summary>The flash's alpha multiplier (flash.js: the strobe colour is 85 % opaque, the red fade opaque).</summary>
        public double FlashAlpha => Reduced ? 1 : Palette.FlashStrobeAlpha;
    }

    /// <summary>
    /// The electrocution sequence's overlays (T-300; main.js <c>animateDeath</c> and flash.js), driven by the rules'
    /// clock: elapsed = <c>Game.DeathSeconds</c> − <c>Game.DeathTime</c> while <c>Game.Dying</c>, so a paused
    /// sequence pauses the flash too and the length is never copied here. After a game over the run is finished and
    /// the world passes dt = 0 to <c>Game.Update</c>, which freezes <c>Game.DeathTime</c>; the overlay then runs on its
    /// own clock, advanced by the frame's dt (main.js <c>death.t += ui.open &amp;&amp; !death.gameOver ? 0 : dt</c>), so the
    /// last sequence still flashes, fades to black and stays black. The flash follows
    /// <see cref="FlashSchedule"/> (at most 2.5 flashes a second; one steady fade with "Reduce flashing"), the view
    /// fades to black over the last <see cref="FlashSchedule.DeathFadeSeconds"/> and back in after the respawn, and the
    /// thud plays <see cref="SoundBank.ThudAtSeconds"/> into the sequence. After a game over the view stays black
    /// under the report. Pure: the Godot <c>FlashOverlay</c> draws the frames.
    /// </summary>
    public sealed class ElectrocutionOverlay
    {
        private bool _wasDying;
        private bool _thudDone;
        private double _fadeIn;
        private double _clock;

        /// <summary>"Reduce flashing", as the running or next sequence uses it (<see cref="Choose"/>).</summary>
        public bool Reduced { get; set; }

        /// <summary>
        /// Takes over the stored choice each frame. Switching it on works at once, also in the middle of a sequence (the
        /// player paused because of the flashes: no more strobe, as in hud.js); switching it off waits for the next one.
        /// </summary>
        public void Choose(bool reduce, bool dying) => Reduced = reduce || (dying && Reduced);

        /// <summary>Forget any sequence (a new run).</summary>
        public void Reset()
        {
            _wasDying = false;
            _thudDone = false;
            _fadeIn = 0;
            _clock = 0;
        }

        /// <summary>
        /// The frame after <paramref name="dt"/> seconds, from the rules' <paramref name="dying"/>,
        /// <paramref name="deathTime"/> (seconds left) and <paramref name="gameOver"/>. While a game-over sequence
        /// runs, <paramref name="dt"/> advances the overlay's own clock even when the rules' clock stands still.
        /// With <paramref name="burning"/> clothes nothing flashes (T-378): only the thud, earlier, and the fade.
        /// </summary>
        public OverlayFrame Tick(double dt, bool dying, double deathTime, bool gameOver, bool burning = false)
        {
            dt = Math.Max(0, double.IsNaN(dt) ? 0 : dt);
            var total = HvGame.Rules.Game.DeathSeconds;
            if (dying)
            {
                var rules = Math.Min(total, Math.Max(0, total - deathTime));
                if (!_wasDying)
                {
                    _thudDone = false;
                    _clock = rules;
                }
                else
                {
                    // Game over: the overlay's own clock (never behind the rules'); else the rules' clock alone.
                    _clock = gameOver ? Math.Max(rules, Math.Min(total, _clock + dt)) : rules;
                }
                _wasDying = true;
                _fadeIn = 0;
                var elapsed = _clock;
                var thud = !_thudDone && elapsed >= (burning ? BurnLook.GroundAt : SoundBank.ThudAtSeconds);
                _thudDone |= thud;
                return new OverlayFrame(burning ? 0 : FlashSchedule.Opacity(elapsed, Reduced), Reduced,
                    FlashSchedule.DeathFade(elapsed, total), thud, elapsed);
            }
            if (_wasDying)
            {
                // The sequence ended: a respawn fades back in, a game over stays black.
                _wasDying = false;
                _fadeIn = gameOver ? 0 : FlashSchedule.DeathFadeSeconds;
                if (gameOver)
                {
                    return new OverlayFrame(0, Reduced, 1, false, -1);
                }
            }
            if (gameOver)
            {
                return new OverlayFrame(0, Reduced, _thudDone ? 1 : 0, false, -1);
            }
            var black = FlashSchedule.FadeIn(_fadeIn);
            _fadeIn = Math.Max(0, _fadeIn - dt);
            return new OverlayFrame(0, Reduced, black, false, -1);
        }
    }
}
