#nullable enable

using System;

namespace HvGame.Xr
{
    /// <summary>
    /// All bright boards and boxes that the game itself shows, hides and moves in the headset (T-572), so that they and the cover of <see cref="XrComfort"/> together are at most three
    /// flashes a second. In every frame: <see cref="Begin"/>, <see cref="Show"/> for each, then <see cref="Throw"/>, the sizes, and <see cref="Move"/> last. What the player's
    /// own head and hands move does not count. The Unity game has a class of the same name: change both. Pure.
    /// </summary>
    public sealed class SteadyBoards
    {
        private readonly SteadyShow[] _all;
        private double _dt;
        private bool _waits, _black, _fades;

        /// <summary>Nothing is shown yet.</summary>
        public SteadyBoards() => _all = new[] { Hand, Finder, Message, Prompt, Outline };

        /// <summary>The board above the left hand.</summary>
        public SteadyShow Hand { get; } = new(SteadyShow.GapS);

        /// <summary>The thermographic camera's board.</summary>
        public SteadyShow Finder { get; } = new();

        /// <summary>The message's box.</summary>
        public SteadyShow Message { get; } = new();

        /// <summary>The prompt's box.</summary>
        public SteadyShow Prompt { get; } = new(SteadyShow.GapS);

        /// <summary>The outline of the aimed object.</summary>
        public SteadyShow Outline { get; } = new(SteadyShow.GapS);

        /// <summary>The size of the message's box.</summary>
        public SteadySize MessageSize { get; } = new();

        /// <summary>The size of the prompt's box.</summary>
        public SteadySize PromptSize { get; } = new();

        /// <summary>Whether the left hand's board stands beside the teleport's arc.</summary>
        public XrAside Aside { get; } = new();

        /// <summary>Where the message and the prompt are on their board.</summary>
        public FreePlace Place { get; } = new();

        /// <summary>For <see cref="XrComfort.Tick"/>: one as long as any of them has come and gone within the time that counts. They are at different places of the view.</summary>
        public int Flashes => Array.Exists(_all, b => b.Paired) ? 1 : 0;

        /// <summary>A frame begins; <paramref name="waits"/>, <paramref name="black"/>, <paramref name="fades"/>: <see cref="XrComfort.SkyWaits"/>, <see cref="XrComfort.Black"/> and <see cref="XrComfort.Fades"/> after the last one.</summary>
        public void Begin(double dt, bool waits, bool black, bool fades = false) => (_dt, _waits, _black, _fades) = (dt, waits, black, fades);

        /// <summary>Whether <paramref name="box"/> is shown in this frame (<see cref="SteadyShow.Tick"/>).</summary>
        public bool Show(SteadyShow box, bool wanted, bool another = false) => box.Tick(_dt, wanted, _waits, _black, another, _fades);

        /// <summary>The left hand throws the teleport's arc, or not.</summary>
        public void Throw(bool throwing)
        {
            Aside.Tick(_dt, throwing, !Hand.Shown || Hand.May);
            if (Aside.Changed && Hand.Shown)
            {
                Hand.Count();
            }
        }

        /// <summary>
        /// Looks for the place of the message and the prompt (<see cref="FreePlace.Tick"/>). They go to another one only together and only if neither has changed within the time that
        /// counts: where one of them was the other may be then.
        /// </summary>
        public void Move(ReadOnlySpan<Area> boxes, ReadOnlySpan<Area> blocked, in Sight sight)
        {
            Place.Tick(_dt, boxes, blocked, sight, Message.Calm && Prompt.Calm);
            if (Place.Changed)
            {
                Message.Count();
                Prompt.Count();
            }
        }
    }
}
