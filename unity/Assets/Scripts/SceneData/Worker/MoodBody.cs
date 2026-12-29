#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>A gesture of the worker's mood (T-471).</summary>
    public enum MoodGesture
    {
        /// <summary>The back of the hand over the forehead.</summary>
        WipeForehead,

        /// <summary>A sip from a small bottle.</summary>
        Drink,

        /// <summary>Both hands in front of the chest.</summary>
        RubHands,

        /// <summary>The right hand brushes the left sleeve.</summary>
        BrushSleeve,

        /// <summary>A look up at the sky.</summary>
        LookUp,

        /// <summary>A slow look around.</summary>
        LookAround,

        /// <summary>Shakes the head.</summary>
        ShakeHead,

        /// <summary>A dismissive wave of the open hand, downwards.</summary>
        Dismiss,
    }

    /// <summary>What a hand does in a moment: where the wrist is and where the fingers point, in the body's frame (metres, −z ahead, +x right).</summary>
    public readonly struct HandAt
    {
        /// <summary>A hand with its wrist and the way of its fingers.</summary>
        public HandAt(Vector3 wrist, Vector3 fingers) => (Wrist, Fingers) = (wrist, fingers);

        /// <summary>Where the wrist is.</summary>
        public Vector3 Wrist { get; }

        /// <summary>Where the fingers point.</summary>
        public Vector3 Fingers { get; }
    }

    /// <summary>
    /// The gestures and the posture of the worker's mood (T-471), for the eye only. Gestures come only while he stands with empty hands and nothing
    /// disturbs (<see cref="MoodCalm"/>); a step, a tool or a danger ends one at once, so they never hold up the player. The rules, the position and
    /// the camera know nothing of them. Pure.
    /// </summary>
    public sealed class MoodBody
    {
        /// <summary>He has stood this long before a gesture; the first comes soon, later ones after a longer rest, seconds.</summary>
        public const double StandS = 2.5, FirstS = 4, FirstMoreS = 4, RestS = 14, RestMoreS = 16;

        /// <summary>A gesture that is broken off fades in this time; the posture changes slowly, seconds.</summary>
        public const double BreakS = 0.15, PostureS = 0.6;

        /// <summary>
        /// The bounce of the cheerful walk, metres: the upper body is highest when one foot passes the other and sinks while the foot lands, as in the walk
        /// itself, until the feet are this far apart. So it stays in time with the drawn steps and with their sound (T-459), and the feet stay on the ground.
        /// </summary>
        public const double BounceM = 0.022, StrideM = 0.6;

        private readonly Random _random;
        private readonly bool _shows;
        private readonly string? _weather;
        private double _wait, _stood, _t, _shake, _posturePitch;
        private bool _broken;
        private MoodGesture? _last;

        /// <summary>The body of <paramref name="mood"/> (null: none) in <paramref name="weather"/>.</summary>
        public MoodBody(WorkerMood? mood, string? weather, Random random)
        {
            (Mood, _weather, _random) = (mood, weather, random);
            _shows = mood != null && MoodChoice.ShowsIn(weather);
            _wait = FirstS + FirstMoreS * random.NextDouble();
        }

        /// <summary>The mood, or null for none.</summary>
        public WorkerMood? Mood { get; }

        /// <summary>The gesture that runs or fades, or null.</summary>
        public MoodGesture? Gesture { get; private set; }

        /// <summary>How far it is, 0 to 1.</summary>
        public double Progress => Gesture is { } g ? Math.Min(1, _t / Seconds(g)) : 0;

        /// <summary>How strongly it shows over the other animations, 0 to 1.</summary>
        public double Weight { get; private set; }

        /// <summary>The shoulders are raised (+) or hang (−), radians.</summary>
        public double Shoulders { get; private set; }

        /// <summary>The head's turn to the side and its nod (+ down), radians.</summary>
        public double HeadYaw { get; private set; }

        /// <inheritdoc cref="HeadYaw"/>
        public double HeadPitch { get; private set; }

        /// <summary>How far the upper body is up in a springy walk, metres.</summary>
        public double Bounce { get; private set; }

        /// <summary>There is a mood and the weather is extreme.</summary>
        public bool Shows => _shows;

        /// <summary>
        /// After an ordinary station in extreme weather: a thumbs-up if cheerful, else a nod. Without a mood he waves as always.
        /// <c>MoodRun.AfterStation</c> knows the exceptions.
        /// </summary>
        public WorkerMove AfterStation => _shows && Mood != WorkerMood.Cheerful ? WorkerMove.Nod : _shows ? WorkerMove.GoodJob : WorkerMove.ThumbsUp;

        /// <summary>Length of <paramref name="gesture"/>, seconds.</summary>
        public static double Seconds(MoodGesture gesture) => gesture switch
        {
            MoodGesture.WipeForehead => 1.9,
            MoodGesture.Drink => 3.6,
            MoodGesture.RubHands => 2.4,
            MoodGesture.BrushSleeve => 2.2,
            MoodGesture.LookUp => 2.6,
            MoodGesture.LookAround => 4.0,
            MoodGesture.ShakeHead => 1.3,
            _ => 1.2,
        };

        /// <summary>The gestures of <paramref name="mood"/> in <paramref name="weather"/>; <paramref name="falls"/>: no rain, snow or ash has stopped here; <paramref name="face"/>: see <see cref="WorkerLook.HandToFace"/>.</summary>
        public static IReadOnlyList<MoodGesture> Of(WorkerMood mood, string? weather, bool falls = true, bool face = true)
        {
            var list = new List<MoodGesture>();
            switch (weather)
            {
                case "heavy_rain" or "thunderstorm" when falls:
                    list.Add(MoodGesture.LookUp);
                    break;
                case "extreme_heat" when face:
                    list.Add(MoodGesture.WipeForehead);
                    list.Add(MoodGesture.Drink);
                    break;
                case "snow":
                    list.Add(MoodGesture.RubHands);
                    break;
                case "volcanic_ash":
                    list.Add(MoodGesture.BrushSleeve);
                    break;
            }
            if (mood == WorkerMood.Quiet)
            {
                list.Add(MoodGesture.LookAround);
            }
            if (mood == WorkerMood.Grumpy)
            {
                list.Add(MoodGesture.ShakeHead);
                list.Add(MoodGesture.Dismiss);
            }
            return list;
        }

        /// <summary>A mistake: a grumpy worker shakes his head about it as soon as he stands and it is calm.</summary>
        public void Mistake() => _shake = _shows && Mood == WorkerMood.Grumpy ? 12 : 0;

        /// <summary>He begins to mumble: head or hand go with it, if he stands.</summary>
        public void Speaks() => _shake = Math.Max(_shake, _shows && Mood == WorkerMood.Grumpy ? 0.1 : 0);

        /// <summary>
        /// One frame: <paramref name="walks"/>: he walks or runs; <paramref name="stride"/>: how far one foot is ahead of the other in a walk, metres, else null; <paramref name="free"/>: empty hands and no other animation, <paramref name="falls"/> and
        /// <paramref name="face"/> as in <see cref="Of"/>.
        /// </summary>
        public void Tick(double dt, Hush hush, bool walks, double? stride, bool free, bool falls = true, bool face = true)
        {
            if (!_shows)
            {
                return;
            }
            dt = Math.Max(0, dt);
            _stood = walks ? 0 : _stood + dt;
            _shake = Math.Max(0, _shake - dt);
            var may = hush == Hush.None && free && !walks;
            if (Gesture is { } running)
            {
                _t += dt;
                var length = Seconds(running);
                _broken |= !may;
                Weight = _broken ? Weight - Math.Max(dt, 1.0 / 120) / BreakS
                    : Math.Min(Math.Min(1, _t / 0.3), (length - _t) / 0.3);
                if (Weight <= 0)
                {
                    (Gesture, Weight) = (null, 0);
                    _wait = RestS + RestMoreS * _random.NextDouble();
                }
            }
            else
            {
                _wait -= hush == Hush.Dialog ? 0 : dt;
                if (may && dt > 0 && _shake > 0 && _stood >= 0.3)
                {
                    Begin(_random.Next(2) == 0 ? MoodGesture.Dismiss : MoodGesture.ShakeHead);
                }
                else if (may && dt > 0 && _wait <= 0 && _stood >= StandS)
                {
                    var list = new List<MoodGesture>(Of(Mood!.Value, _weather, falls, face));
                    if (list.Count > 1 && _last is { } last)
                    {
                        list.Remove(last);
                    }
                    if (list.Count > 0)
                    {
                        Begin(list[_random.Next(list.Count)]);
                    }
                }
            }
            Posture(dt, hush == Hush.None, walks, stride, falls);
        }

        /// <summary>For CI's pictures and tests: <paramref name="gesture"/> begins now; it still ends if he may not make it.</summary>
        public void Show(MoodGesture gesture) => Begin(gesture);

        private void Begin(MoodGesture gesture)
        {
            (Gesture, _last, _t, Weight, _shake, _broken) = (gesture, gesture, 0, 0, 0, false);
        }

        /// <summary>The respawn, the death: as without a mood at once.</summary>
        public void Reset() => (Gesture, Weight, Shoulders, HeadYaw, HeadPitch, Bounce, _posturePitch, _stood) = (null, 0, 0, 0, 0, 0, 0, 0);

        private void Posture(double dt, bool calm, bool walks, double? stride, bool falls)
        {
            var cold = falls && (_weather is "heavy_rain" or "snow");
            var slippery = _weather is "snow" or "volcanic_ash";
            var share = 1 - Math.Exp(-dt / (PostureS / 3));
            var shoulders = !calm ? 0 : cold ? Mood == WorkerMood.Cheerful ? 0.18 : 0.4 : Mood == WorkerMood.Grumpy ? -0.2 : 0;
            Shoulders += (shoulders - Shoulders) * share;
            // Careful steps on snow and ash: the eyes are on the ground, in every mood.
            var pitch = !calm ? 0 : walks && slippery ? 0.26 : Mood == WorkerMood.Grumpy ? 0.12 : 0;
            _posturePitch += (pitch - _posturePitch) * share;
            var springs = calm && walks && stride != null && Mood == WorkerMood.Cheerful && !slippery;
            var bounce = springs ? BounceM * (1 - Smooth(Math.Abs(stride!.Value) / StrideM)) : 0;
            Bounce += (bounce - Bounce) * (1 - Math.Exp(-dt / 0.03));
            (HeadYaw, HeadPitch) = (0, _posturePitch);
            var f = Progress;
            switch (Gesture)
            {
                case MoodGesture.ShakeHead:
                    HeadYaw = Weight * 0.32 * Math.Sin(2 * Math.PI * 2.5 * f) * (1 - 0.4 * f);
                    break;
                case MoodGesture.LookUp:
                    HeadPitch -= Weight * 0.42 * Smooth(f / 0.3) * Smooth((1 - f) / 0.3);
                    HeadYaw = Weight * 0.18 * Math.Sin(2 * Math.PI * f);
                    break;
                case MoodGesture.LookAround:
                    HeadYaw = Weight * 0.55 * Math.Sin(2 * Math.PI * f);
                    break;
                case MoodGesture.Drink:
                    HeadPitch -= Weight * 0.3 * Drinking(f);
                    break;
                case MoodGesture.WipeForehead:
                    HeadPitch += Weight * 0.12 * Math.Sin(Math.PI * f);
                    break;
                case MoodGesture.Dismiss:
                    HeadYaw = -Weight * 0.2 * Math.Sin(Math.PI * f); // looks away from the hand
                    break;
            }
        }

        private static double Smooth(double x)
        {
            x = Math.Clamp(x, 0, 1);
            return x * x * (3 - 2 * x);
        }

        // ---- the hands --------------------------------------------------------------------------------------------

        private static readonly Vector3 Hanging = new(0.2f, 0.98f, -0.13f), Down = new(0, -0.95f, -0.3f);

        /// <summary>The mouth of the bottle is here while he drinks; it is this long, and he holds it at this place from its mouth, metres.</summary>
        public static readonly Vector3 Mouth = new(0, 1.553f, -0.19f);

        /// <inheritdoc cref="Mouth"/>
        public const float BottleM = 0.21f, HeldAtM = 0.13f;

        /// <summary>The bottle, its mouth at the origin and its bottom downwards.</summary>
        public static readonly IReadOnlyList<ToolPart> BottleParts = new[]
        {
            new ToolPart(ToolShape.Cylinder, 0.012, 0.014, 0.022, 0xeeeeee, 0, -0.011, 0), new ToolPart(ToolShape.Cylinder, 0.014, 0.032, 0.03, 0x5aa0c8, 0, -0.036, 0),
            new ToolPart(ToolShape.Cylinder, 0.033, 0.033, BottleM - 0.055, 0x5aa0c8, 0, -0.051 - (BottleM - 0.055) / 2, 0),
            new ToolPart(ToolShape.Cylinder, 0.0335, 0.0335, 0.05, 0xeeeeee, 0, -0.17, 0),
        };

        private const float WristToGripM = 0.1f;

        private static double Drinking(double f) => Smooth((f - 0.34) / 0.12) * Smooth((0.76 - f) / 0.12);

        /// <summary>The bottle at <paramref name="f"/> of the drinking: its mouth and the way to its bottom; it comes from behind the hip, so it is seen only between.</summary>
        public static (Vector3 Mouth, Vector3 Along, bool Seen) Bottle(double f)
        {
            var up = (float)(Smooth((f - 0.12) / 0.24) * Smooth((0.97 - f) / 0.2));
            var tip = (float)Drinking(f);
            var along = Vector3.Normalize(Vector3.Lerp(new Vector3(0.1f, -1, -0.15f), new Vector3(0.3f, 0.12f, -0.95f), 0.55f * up + 0.45f * tip));
            var mouth = Vector3.Lerp(new Vector3(0.2f, 1.25f, 0.02f), Mouth, up);
            return (mouth, along, f is > 0.12 and < 0.97);
        }

        /// <summary>The right and the left hand at <paramref name="f"/> of <paramref name="gesture"/>; null: this arm moves as always.</summary>
        public static (HandAt? Right, HandAt? Left) Hands(MoodGesture gesture, double f)
        {
            var up = (float)(Smooth(f / 0.25) * Smooth((1 - f) / 0.25));
            HandAt Raise(Vector3 wrist, Vector3 fingers) => new HandAt(Vector3.Lerp(Hanging, wrist, up), Vector3.Normalize(Vector3.Lerp(Down, fingers, up)));
            static HandAt Mirror(HandAt h) => new HandAt(h.Wrist * new Vector3(-1, 1, 1), h.Fingers * new Vector3(-1, 1, 1));
            switch (gesture)
            {
                case MoodGesture.WipeForehead:
                    var over = (float)Smooth((f - 0.3) / 0.4);
                    return (Raise(new Vector3(0.09f + 0.09f * over, 1.6f, -0.27f + 0.03f * over), new Vector3(-0.96f, 0.25f, 0.05f)), null);
                case MoodGesture.Drink:
                    var (mouth, along, _) = Bottle(f);
                    var grip = mouth + along * HeldAtM;
                    var side = Vector3.Normalize(new Vector3(0.55f, -0.8f, 0.25f)); // from the bottle back to the wrist
                    var hand = Vector3.Normalize(-side);
                    var start = (float)(Smooth(f / 0.14) * Smooth((1 - f) / 0.08));
                    return (new HandAt(Vector3.Lerp(Hanging, grip - hand * WristToGripM, start), Vector3.Normalize(Vector3.Lerp(Down, hand, start))), null);
                case MoodGesture.RubHands:
                    var rub = 0.022f * MathF.Sin((float)(2 * Math.PI * 6 * f)) * up;
                    var right = Raise(new Vector3(0.065f, 1.15f, -0.27f), new Vector3(-0.42f, 0.35f, -0.84f));
                    var left = Mirror(right);
                    return (new HandAt(right.Wrist + new Vector3(0, 0.5f * rub, -rub), right.Fingers), new HandAt(left.Wrist + new Vector3(0, -0.5f * rub, rub), left.Fingers));
                case MoodGesture.BrushSleeve:
                    var stroke = (float)Math.Abs(Math.Sin(Math.PI * 1.5 * Math.Clamp((f - 0.2) / 0.6, 0, 1)));
                    var held = Raise(new Vector3(0.13f, 1.1f, -0.3f), new Vector3(-0.2f, -0.05f, -0.97f));
                    return (Raise(new Vector3(-0.1f, 1.3f - 0.13f * stroke, -0.275f - 0.03f * stroke), new Vector3(-0.85f, -0.35f, 0.1f)), Mirror(held));
                case MoodGesture.Dismiss:
                    var throwing = (float)Smooth((f - 0.35) / 0.25);
                    return (Raise(Vector3.Lerp(new Vector3(0.2f, 1.26f, -0.3f), new Vector3(0.36f, 1.12f, -0.25f), throwing),
                        Vector3.Lerp(new Vector3(-0.1f, 0.75f, -0.65f), new Vector3(0.6f, -0.45f, -0.65f), throwing)), null);
                default:
                    return (null, null);
            }
        }
    }

    /// <summary>An arm that reaches for a place: where the elbow goes (two bones of fixed length). Pure.</summary>
    public static class ArmReach
    {
        /// <summary>
        /// The elbow and the wrist for a shoulder at <paramref name="shoulder"/> and a wrist wanted at <paramref name="wrist"/>; out of reach the arm
        /// is almost straight towards it. The elbow bends towards <paramref name="pole"/>.
        /// </summary>
        public static (Vector3 Elbow, Vector3 Wrist) Bend(Vector3 shoulder, Vector3 wrist, float upper, float lower, Vector3 pole)
        {
            var way = wrist - shoulder;
            var far = Math.Clamp(way.Length(), Math.Abs(upper - lower) + 0.01f, 0.995f * (upper + lower));
            var ahead = Vector3.Normalize(way);
            var side = Vector3.Normalize(pole - ahead * Vector3.Dot(pole, ahead));
            var along = (upper * upper - lower * lower + far * far) / (2 * far);
            var out_ = MathF.Sqrt(Math.Max(0, upper * upper - along * along));
            return (shoulder + ahead * along + side * out_, shoulder + ahead * far);
        }

        /// <summary>Where the right (+1) or left (−1) elbow bends: down, out and a little back.</summary>
        public static Vector3 Pole(float side) => new(0.6f * side, -0.8f, 0.25f);
    }
}
