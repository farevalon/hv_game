#nullable enable

using System;

namespace HvGame.Xr
{
    /// <summary>
    /// The changes of one bright board or box (T-572): of appearing, vanishing, growing and changing its place at most two within <see cref="WindowS"/>, so that it comes to a place of
    /// the view at most once in that time and leaves it at most once. What comes too early waits. A prompt at the edge of what the hand aims at, or a hand that the headset loses for a
    /// moment, would else flicker, and in a dark view that is a flash (WCAG 2.3.1). Two changes are one flash: then it is <see cref="Paired"/>, and <see cref="XrComfort"/> counts it among
    /// its pulses. What changes in the black of a jump is seen by nobody and not booked. The Unity game has a class of the same name: change both. Pure.
    /// </summary>
    public sealed class SteadyShow
    {
        /// <summary>The time that is looked at, seconds: a little more than WCAG's second, as in <see cref="XrComfort"/>.</summary>
        public const double WindowS = 1.1;

        /// <summary>A gap in what is wanted shorter than this is none, seconds: the hand goes from one object to the next, or trembles at an edge.</summary>
        public const double GapS = 0.3;

        private readonly double _gap;
        private double _last = double.PositiveInfinity, _before = double.PositiveInfinity; // seconds since the last change, and since the one before it
        private double _unwanted = double.PositiveInfinity;
        private bool _waits, _black, _fades, _booked;

        /// <summary>Hidden; <paramref name="gap"/>: gaps up to this are bridged, seconds (<see cref="GapS"/>).</summary>
        public SteadyShow(double gap = 0) => _gap = gap;

        /// <summary>It is shown.</summary>
        public bool Shown { get; private set; }

        /// <summary>It appeared or vanished in this frame, or something else may be shown from now on.</summary>
        public bool Changed { get; private set; }

        /// <summary>There is room for one more change. Everything in one frame is one change.</summary>
        public bool May => _black || _booked || !_fades && _before > WindowS && (!_waits || _last > WindowS);

        /// <summary>It has not changed within the time that counts, or only in this frame.</summary>
        public bool Calm => _black || _booked || !_fades && _last > WindowS;

        /// <summary>It has changed twice within the time that counts: a flash.</summary>
        public bool Paired => _before <= WindowS;

        /// <summary>
        /// Goes on by one frame, also in the pause; <paramref name="wanted"/>: it should be seen; <paramref name="waits"/>: a second change would be one flash too many now
        /// (<see cref="XrComfort.SkyWaits"/>); <paramref name="black"/>: the view is black (<see cref="XrComfort.Black"/>); <paramref name="fades"/>: it is just opening or closing
        /// (<see cref="XrComfort.Fades"/>), and a change in the middle of that would be two turns of the light more, not one; <paramref name="another"/>: something else, or somewhere
        /// else, should be shown than now. That is one change too, and only when <see cref="Changed"/> says so may it be made. Returns <see cref="Shown"/>.
        /// </summary>
        public bool Tick(double dt, bool wanted, bool waits = false, bool black = false, bool another = false, bool fades = false)
        {
            dt = Math.Max(0, dt);
            (_last, _before, _waits, _black, _fades, _booked) = (_last + dt, _before + dt, waits, black, fades, false);
            _unwanted = wanted ? 0 : _unwanted + dt;
            var show = wanted || Shown && _unwanted < _gap && !black;
            Changed = (show != Shown || wanted && another) && May;
            if (Changed)
            {
                Shown = show;
                Count();
            }
            return Shown;
        }

        /// <summary>Books a change that was made elsewhere: it has grown, shrunk or moved.</summary>
        public void Count()
        {
            if (!_black && !_booked)
            {
                (_before, _last, _booked) = (_last, 0, true);
            }
        }
    }

    /// <summary>
    /// The size of a bright box whose text changes (T-572): larger at once, since the text must have its room; smaller only when nothing that large was
    /// needed, and the box has not changed, for <see cref="SteadyShow.WindowS"/>. Between two things side by side the prompt would else gain and lose a line many times a second. The Unity
    /// game has a class of the same name: change both. Pure.
    /// </summary>
    public sealed class SteadySize
    {
        private double _less;
        private bool _new;

        /// <summary>The width now.</summary>
        public double Width { get; private set; }

        /// <summary>The height now.</summary>
        public double Height { get; private set; }

        /// <summary>Goes on by one frame, after <paramref name="box"/>; <paramref name="width"/>, <paramref name="height"/>: what the text needs.</summary>
        public void Tick(double dt, double width, double height, SteadyShow box)
        {
            var (wider, less) = (width > Width || height > Height, width < Width || height < Height);
            _less = less && !wider ? _less + Math.Max(0, dt) : 0;
            var free = !box.Shown || box.Changed || _new; // nobody has seen it in another size; its text may be measured one frame after it appears
            _new = box.Shown && box.Changed;
            if (free)
            {
                (Width, Height, _less) = (width, height, 0);
            }
            else if (wider || _less > SteadyShow.WindowS && box.Calm)
            {
                (Width, Height, _less) = wider ? (Math.Max(Width, width), Math.Max(Height, height), 0) : (width, height, 0);
                box.Count();
            }
        }
    }
}
