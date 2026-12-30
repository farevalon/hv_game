#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.Ui;

namespace HvGame.Audio
{
    // The voice of the worker's mood (T-470): one player, filled by MoodVoice.
    public partial class AudioDirector
    {
        private AudioStreamPlayer? _mouth;
        private (WorkerMood Mood, bool Masked)? _voiceOf;
        private AudioStreamWav[] _voice = Array.Empty<AudioStreamWav>();

        /// <summary>The worker hums or mumbles now: for tests.</summary>
        public bool Speaks => _mouth?.Playing == true;

        /// <summary>Renders the sounds of <paramref name="voice"/> behind the start screen, so that nothing stutters in play; ends one that still plays.</summary>
        public void Prepare(MoodVoice voice)
        {
            _mouth?.Stop();
            if (voice is { HasVoice: true, Mood: { } mood } && _voiceOf != (mood, voice.Masked))
            {
                _voiceOf = (mood, voice.Masked);
                _voice = Enumerable.Range(0, voice.Count).Select(i => Stream(MoodVoice.Render(mood, i, voice.Masked))).ToArray();
            }
        }

        /// <summary>This frame of <paramref name="voice"/>.</summary>
        public void Speak(MoodVoice voice)
        {
            if (voice is { Began: true, Playing: { } sound })
            {
                _mouth ??= NewPlayer("Worker's voice", _voice[sound]);
                _mouth.Stream = _voice[sound];
                _mouth.VolumeDb = 0;
                _mouth.Play();
            }
            else if (_mouth is { Playing: true })
            {
                if (voice.Playing == null)
                {
                    _mouth.Stop();
                }
                else
                {
                    _mouth.VolumeDb = Db(voice.Level);
                }
            }
        }
    }
}
