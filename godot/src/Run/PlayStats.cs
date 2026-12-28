#nullable enable

using System;
using System.Globalization;

namespace HvGame.Run
{
    /// <summary>
    /// The frame times of normal play for the log (T-394): mean, the slowest 1 % and the worst, also in the half second after the
    /// tool in hand changed. Dialogs do not count, nor the first <see cref="SkipS"/> of play, when shaders compile. Nothing about the player or the computer.
    /// Pure (no Godot types); adding a frame allocates nothing.
    /// </summary>
    public sealed class PlayStats
    {
        /// <summary>Seconds left out at the start, and seconds counted as "after a tool change".</summary>
        public const double SkipS = 2, AfterToolS = 0.5;

        private const double BinMs = 0.25;

        private readonly int[] _bins = new int[1200]; // up to 300 ms; the last one also holds everything slower
        private double _played, _total, _sinceTool = double.MaxValue;
        private int _least, _most;
        private string? _tool;
        private bool _wasPlaying;

        /// <summary>Frames counted.</summary>
        public int Frames { get; private set; }

        /// <summary>The slowest frame, ms.</summary>
        public double WorstMs { get; private set; }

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

        /// <summary>One frame of <paramref name="ms"/> with <paramref name="tool"/> in hand and a 3D picture of <paramref name="lines"/>.</summary>
        public void Add(double ms, bool inPlay, string? tool, int lines)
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
            WorstMs = Math.Max(WorstMs, ms);
            if (_sinceTool <= AfterToolS)
            {
                WorstAfterToolMs = Math.Max(WorstAfterToolMs, ms);
            }
            (_least, _most) = (_least == 0 ? lines : Math.Min(_least, lines), Math.Max(_most, lines));
        }

        /// <summary>Begins again.</summary>
        public void Reset()
        {
            Array.Clear(_bins);
            (Frames, WorstMs, WorstAfterToolMs, _played, _total, _least, _most, _tool) = (0, 0, 0, 0, 0, 0, 0, null);
            (_sinceTool, _wasPlaying) = (double.MaxValue, false);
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
            var tool = WorstAfterToolMs > 0 ? string.Create(CultureInfo.InvariantCulture, $"{WorstAfterToolMs:0.0} ms") : "none";
            return string.Create(CultureInfo.InvariantCulture,
                $"[Display] {name}: window {width}x{height}, 3D {picture} ({mode}), quality {quality}; {Fps:0.0} fps, 1 % slower than {SlowestPercentMs:0.0} ms, worst {WorstMs:0.0} ms, worst after a tool change {tool} ({Frames} frames)");
        }
    }
}
