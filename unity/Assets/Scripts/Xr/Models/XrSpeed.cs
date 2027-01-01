#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using HvGame.Rules;

namespace HvGame.Game
{
    /// <summary>One picture for the log of the speed.</summary>
    public readonly struct XrFrame
    {
        /// <summary>All its values.</summary>
        public XrFrame(double ms, bool playing, bool dying, bool moved, string? tool, QualityLevel quality, double frameMs, long bytes, int collections, int full)
        {
            Ms = ms;
            Playing = playing;
            Dying = dying;
            Moved = moved;
            Tool = tool;
            Quality = quality;
            FrameMs = frameMs;
            Bytes = bytes;
            Collections = collections;
            Full = full;
        }

        /// <summary>Real time since the last one.</summary>
        public double Ms { get; }

        /// <summary>No dialog is open and the run goes on.</summary>
        public bool Playing { get; }

        /// <summary>The sequence of an accident runs.</summary>
        public bool Dying { get; }

        /// <summary>The view jumped or turned by a step.</summary>
        public bool Moved { get; }

        /// <summary>The tool in hand.</summary>
        public string? Tool { get; }

        /// <summary>The graphics quality.</summary>
        public QualityLevel Quality { get; }

        /// <summary>The time it should have taken.</summary>
        public double FrameMs { get; }

        /// <summary>Everything .NET has allocated on the main thread so far.</summary>
        public long Bytes { get; }

        /// <summary>How often .NET has collected new garbage so far; on the Quest (Mono) without the full ones.</summary>
        public int Collections { get; }

        /// <summary>How often all of it.</summary>
        public int Full { get; }
    }

    /// <summary>
    /// The speed in the headset for the log (T-511): one line for every <see cref="LineS"/> of play, and one for a run. Pictures a second, late ones, the worst and what
    /// happened then, what was drawn, and .NET's garbage. Dialogs do not count, nor the first <see cref="PlayStats.SkipS"/> of a run. Nothing about the player.
    /// Pure; a picture allocates nothing. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public sealed class XrSpeed
    {
        /// <summary>Seconds of play in one line.</summary>
        public const double LineS = 30;

        /// <summary>What is drawn is asked for in every seventh picture: the boards in play are drawn in every fourth, so all kinds of pictures are met.</summary>
        public const int SampleEvery = 7;

        /// <summary>A step of the view, a change of tools or an event of the rules explains a slow picture for so long, seconds.</summary>
        public const double AfterS = 0.5;

        private readonly struct Cause
        {
            public Cause(PlayMoment moments, bool moved, string? @event)
            {
                Moments = moments;
                Moved = moved;
                Event = @event;
            }

            public PlayMoment Moments { get; }

            public bool Moved { get; }

            public string? Event { get; }
        }

        private sealed class Tally
        {
            private int _frames, _late, _samples, _collections, _full, _qualities;
            private double _worst, _worstAt;
            private long _draws, _mostDraws, _triangles, _mostTriangles, _bytes;
            private (int Width, int Height) _least, _most;
            private Cause _cause;

            public double Seconds { get; private set; }

            public int Frames => _frames;

            public void Add(in XrFrame f, long bytes, int collections, int full, double clock, Cause cause)
            {
                _frames++;
                Seconds += f.Ms / 1000;
                _late += f.Ms > PictureScale.LateShare * f.FrameMs ? 1 : 0;
                _qualities |= 1 << (int)f.Quality;
                (_bytes, _collections, _full) = (_bytes + bytes, _collections + collections, _full + full);
                if (f.Ms > _worst)
                {
                    (_worst, _worstAt, _cause) = (f.Ms, clock, cause);
                }
            }

            public void Drawn(long draws, long triangles, int width, int height)
            {
                _samples++;
                (_draws, _triangles) = (_draws + draws, _triangles + triangles);
                (_mostDraws, _mostTriangles) = (Math.Max(_mostDraws, draws), Math.Max(_mostTriangles, triangles));
                _least = _samples == 1 || height < _least.Height ? (width, height) : _least;
                _most = height > _most.Height ? (width, height) : _most;
            }

            public void Clear()
            {
                (_frames, _late, _samples, _collections, _full, _qualities, Seconds) = (0, 0, 0, 0, 0, 0, 0);
                (_worst, _worstAt, _draws, _mostDraws, _triangles, _mostTriangles, _bytes) = (0, 0, 0, 0, 0, 0, 0);
                (_least, _most, _cause) = ((0, 0), (0, 0), default);
            }

            public string Line(string name, double clock)
            {
                var qualities = new List<string>();
                foreach (var level in (QualityLevel[])Enum.GetValues(typeof(QualityLevel)))
                {
                    if ((_qualities & 1 << (int)level) != 0)
                    {
                        qualities.Add(GraphicsQuality.NameOf(level));
                    }
                }
                static string Size((int Width, int Height) s) => $"{s.Width} x {s.Height}";
                var size = _most.Height == 0 ? "picture size not known" : (_least == _most ? Size(_most) : $"{Size(_least)} to {Size(_most)}") + " pixels for each eye";
                var n = Math.Max(1, _samples);
                return FormattableString.Invariant(
                    $"[Speed] {name}{Seconds:0} s of play, quality {string.Join(" and ", qualities)}: {_frames / Math.Max(1e-9, Seconds):0.0} pictures a second, {_late} late ({100.0 * _late / Math.Max(1, _frames):0.0} %), worst {_worst:0.0} ms {clock - _worstAt:0} s ago ({Words(_cause)}); {_draws / n} draw calls (most {_mostDraws}), {_triangles / n} triangles (most {_mostTriangles}), {size}; garbage {_bytes / 1e6:0.0} MB, collected {_collections} small, {_full} full");
            }

            private static string Words(Cause cause)
            {
                var words = new List<string>();
                if (cause.Moments != PlayMoment.None)
                {
                    words.Add(PlayMoments.Words(cause.Moments));
                }
                if (cause.Moved)
                {
                    words.Add("the view jumped or turned");
                }
                if (cause.Event != null)
                {
                    words.Add($"event {cause.Event}");
                }
                return words.Count == 0 ? PlayMoments.Words(PlayMoment.None) : string.Join(", ", words);
            }
        }

        private readonly Tally _line = new(), _run = new();
        private readonly PlayMoments _moments = new();
        private double _clock, _played, _sinceMove = AfterS, _sinceTool = AfterS, _sinceEvent = AfterS;
        private string? _tool, _event;
        private long _bytes;
        private int _collections, _full, _frame, _told;
        private bool _playing;
        private QualityLevel? _quality;

        /// <summary>The next picture should be followed by <see cref="Drawn"/>.</summary>
        public bool WantsDrawn => _playing && _played > PlayStats.SkipS && _frame % SampleEvery == 0;

        /// <summary>An event of the rules; its arguments are not kept. Those that happen all the time explain nothing.</summary>
        public void Hear(GameEvent e)
        {
            if (e.Name is not ("sound" or "say" or "lives" or "held"))
            {
                (_event, _sinceEvent) = (e.Name, 0);
            }
        }

        /// <summary>One picture; returns the line that is due, or null.</summary>
        public string? Add(in XrFrame f)
        {
            var s = f.Ms / 1000;
            _clock += s;
            var (bytes, collections, full) = (f.Bytes - _bytes, f.Collections - _collections, f.Full - _full);
            (_bytes, _collections, _full) = (f.Bytes, f.Collections, f.Full);
            var changed = _quality != null && _quality != f.Quality;
            _quality = f.Quality;
            _sinceMove = f.Moved ? 0 : _sinceMove + s;
            _sinceTool = f.Tool != _tool ? 0 : _sinceTool + s;
            _sinceEvent += s;
            _tool = f.Tool;
            var moments = _moments.Of(f.Ms, f.Playing, f.Dying, 1, (int)f.Quality, f.Collections + f.Full);
            // A line has one quality: what was measured with the last one is told now.
            var line = changed && _line.Seconds >= 1 ? Tell() : null;
            if (changed)
            {
                _line.Clear();
            }
            var counts = f.Playing && _playing; // the picture that closed the dialog is not one of play
            _playing = f.Playing;
            if (!counts)
            {
                return line;
            }
            _played += s;
            if (_played <= PlayStats.SkipS)
            {
                return line;
            }
            _frame++;
            var cause = new Cause(moments | (_sinceTool < AfterS ? PlayMoment.Tool : 0), _sinceMove < AfterS, _sinceEvent < AfterS ? _event : null);
            _line.Add(f, bytes, collections, full, _clock, cause);
            _run.Add(f, bytes, collections, full, _clock, cause);
            return line ?? (_line.Seconds >= LineS ? Tell() : null);
        }

        /// <summary>What the last picture took: draw calls and triangles of all it is made of, and its size for one eye.</summary>
        public void Drawn(long draws, long triangles, int width, int height)
        {
            _line.Drawn(draws, triangles, width, height);
            _run.Drawn(draws, triangles, width, height);
        }

        private string Tell()
        {
            var line = _line.Line("", _clock);
            _line.Clear();
            return line;
        }

        /// <summary>The run until now, if there is anything new to tell: the headset may end the app without another word.</summary>
        public string? SoFar()
        {
            if (_run.Frames == _told)
            {
                return null;
            }
            _told = _run.Frames;
            return _run.Line("run so far, ", _clock);
        }

        /// <summary>The run is over: its line, or null without any play.</summary>
        public string? End()
        {
            var line = _run.Frames > 0 ? _run.Line("run, ", _clock) : null;
            _line.Clear();
            _run.Clear();
            _moments.Reset();
            (_played, _told, _playing, _event) = (0, 0, false, null);
            return line;
        }
    }
}
