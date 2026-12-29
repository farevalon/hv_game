#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>What went on around a frame of play, to explain a slow one in the log (T-399).</summary>
    [Flags]
    public enum PlayMoment
    {
        /// <summary>Nothing special.</summary>
        None = 0,

        /// <summary>The first seconds of the run.</summary>
        Start = 1,

        /// <summary>A dialog was closed.</summary>
        Dialog = 2,

        /// <summary>The 3D picture got another resolution.</summary>
        Resolution = 4,

        /// <summary>Another graphics quality was chosen.</summary>
        Quality = 8,

        /// <summary>The worker is electrocuted, burns, or stands up again.</summary>
        Death = 16,

        /// <summary>The tool in hand changed.</summary>
        Tool = 32,

        /// <summary>.NET collected all garbage in this frame.</summary>
        Garbage = 64,
    }

    /// <summary>Finds the <see cref="PlayMoment"/>s from what changes between two frames. Pure, without allocations.</summary>
    public sealed class PlayMoments
    {
        /// <summary>Seconds after a change that count to it, and the first seconds of a run.</summary>
        public const double AfterS = 1, StartS = 5;

        private double _start, _dialog = AfterS, _resolution = AfterS, _quality = AfterS, _death = AfterS;
        private int _lines, _level, _collections;

        /// <summary>The moments of a frame of <paramref name="ms"/>; time runs only <paramref name="inPlay"/>.</summary>
        public PlayMoment Of(double ms, bool inPlay, bool dying, int lines, int quality, int collections)
        {
            var s = inPlay ? ms / 1000 : 0;
            (_start, _dialog) = (_start + s, inPlay ? _dialog + s : 0);
            _death = dying ? 0 : _death + s;
            _resolution = lines != _lines && _lines != 0 ? 0 : _resolution + s;
            _quality = quality != _level && _lines != 0 ? 0 : _quality + s;
            var garbage = collections != _collections;
            (_lines, _level, _collections) = (lines, quality, collections);
            return (_start <= StartS ? PlayMoment.Start : 0) | (_dialog < AfterS ? PlayMoment.Dialog : 0)
                | (_resolution < AfterS ? PlayMoment.Resolution : 0) | (_quality < AfterS ? PlayMoment.Quality : 0)
                | (_death < AfterS ? PlayMoment.Death : 0) | (garbage ? PlayMoment.Garbage : 0);
        }

        /// <summary>A new run.</summary>
        public void Reset() => (_start, _dialog, _resolution, _quality, _death) = (0, AfterS, AfterS, AfterS, AfterS);

        /// <summary>The words for the log.</summary>
        public static string Words(PlayMoment moments)
        {
            var words = new System.Collections.Generic.List<string>();
            void Add(PlayMoment one, string word)
            {
                if ((moments & one) != 0)
                {
                    words.Add(word);
                }
            }
            Add(PlayMoment.Start, "first seconds");
            Add(PlayMoment.Dialog, "dialog closed");
            Add(PlayMoment.Quality, "quality changed");
            Add(PlayMoment.Resolution, "3D resolution changed");
            Add(PlayMoment.Death, "death sequence");
            Add(PlayMoment.Tool, "tool changed");
            Add(PlayMoment.Garbage, "garbage collection");
            return words.Count == 0 ? "nothing special" : string.Join(", ", words);
        }
    }

    /// <summary>
    /// The frame times of normal play for the log (T-394): mean, the share of late ones, the slowest 1 % and the worst with its moment, also in the half second after the
    /// tool in hand changed. Dialogs do not count, nor the first <see cref="SkipS"/> of play, when shaders compile. Nothing about the player or the computer.
    /// Pure; adding a frame allocates nothing. Version 3's class of the same name (T-420), with the same line.
    /// </summary>
    public sealed class PlayStats
    {
        /// <summary>Seconds left out at the start, and seconds counted as "after a tool change".</summary>
        public const double SkipS = 2, AfterToolS = 0.5;

        private const double BinMs = 0.25;

        private readonly int[] _bins = new int[1200]; // up to 300 ms; the last one also holds everything slower
        private double _played, _total, _sinceTool = double.MaxValue;
        private int _least, _most, _late;
        private string? _tool;
        private bool _wasPlaying;

        /// <summary>Frames counted.</summary>
        public int Frames { get; private set; }

        /// <summary>The slowest frame, ms.</summary>
        public double WorstMs { get; private set; }

        /// <summary>Seconds of play until the slowest frame, and what went on.</summary>
        public double WorstAt { get; private set; }

        /// <summary>What went on around the slowest frame.</summary>
        public PlayMoment WorstMoments { get; private set; }

        /// <summary>The share of late frames (<see cref="PictureScale.LateShare"/>), 0-1.</summary>
        public double Late => Frames > 0 ? (double)_late / Frames : 0;

        /// <summary>The slowest frame shortly after a tool change, ms; 0 without one.</summary>
        public double WorstAfterToolMs { get; private set; }

        /// <summary>Mean frames a second.</summary>
        public double Fps => _total > 0 ? 1000 * Frames / _total : 0;

        /// <summary>The time that 99 % of the frames keep, ms (to a quarter of a millisecond).</summary>
        public double SlowestPercentMs
        {
            get
            {
                var left = Math.Max(1, Frames / 100);
                for (var i = _bins.Length - 1; i >= 0; i--)
                {
                    left -= _bins[i];
                    if (left <= 0)
                    {
                        return i == _bins.Length - 1 ? WorstMs : Math.Min(WorstMs, (i + 1) * BinMs);
                    }
                }
                return 0;
            }
        }

        /// <summary>One frame of <paramref name="ms"/> with <paramref name="tool"/> in hand and a 3D picture of <paramref name="lines"/>;
        /// it should have taken <paramref name="frameMs"/>.</summary>
        public void Add(double ms, bool inPlay, string? tool, int lines, double frameMs, PlayMoment moments = PlayMoment.None)
        {
            if (!inPlay || !_wasPlaying)
            {
                (_wasPlaying, _tool) = (inPlay, tool); // the frame that closed the dialog is not one of play
                return;
            }
            _sinceTool = tool == _tool ? _sinceTool + ms / 1000 : 0;
            _tool = tool;
            _played += ms / 1000;
            if (_played <= SkipS)
            {
                return;
            }
            Frames++;
            _total += ms;
            _bins[Math.Clamp((int)(ms / BinMs), 0, _bins.Length - 1)]++;
            _late += ms > PictureScale.LateShare * frameMs ? 1 : 0;
            if (ms > WorstMs)
            {
                (WorstMs, WorstAt, WorstMoments) = (ms, _played, moments | (_sinceTool <= AfterToolS ? PlayMoment.Tool : 0));
            }
            if (_sinceTool <= AfterToolS)
            {
                WorstAfterToolMs = Math.Max(WorstAfterToolMs, ms);
            }
            (_least, _most) = (_least == 0 ? lines : Math.Min(_least, lines), Math.Max(_most, lines));
        }

        /// <summary>Begins again.</summary>
        public void Reset()
        {
            Array.Clear(_bins, 0, _bins.Length);
            (Frames, WorstMs, WorstAfterToolMs, _played, _total, _least, _most, _tool) = (0, 0, 0, 0, 0, 0, 0, null);
            (_sinceTool, _wasPlaying, _late, WorstAt, WorstMoments) = (double.MaxValue, false, 0, 0, PlayMoment.None);
        }

        /// <summary>The line for the log; <paramref name="width"/> and <paramref name="height"/> are the window's.</summary>
        public string Line(string name, int width, int height, string mode, string quality)
        {
            if (Frames == 0)
            {
                return $"[Display] {name}: no play measured";
            }
            string Size(int lines) => $"{(int)Math.Round((double)width * lines / Math.Max(1, height))}x{lines}";
            var picture = _least == _most ? Size(_most) : $"{Size(_least)} to {Size(_most)}";
            var tool = WorstAfterToolMs > 0 ? FormattableString.Invariant($"{WorstAfterToolMs:0.0} ms") : "none";
            return FormattableString.Invariant(
                $"[Display] {name}: window {width}x{height}, 3D {picture} ({mode}), quality {quality}; {Fps:0.0} fps, {100 * Late:0.0} % late, 1 % slower than {SlowestPercentMs:0.0} ms, worst {WorstMs:0.0} ms at {WorstAt:0} s ({PlayMoments.Words(WorstMoments)}), worst after a tool change {tool} ({Frames} frames)");
        }
    }
}
