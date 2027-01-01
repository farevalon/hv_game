#nullable enable

namespace HvGame.Game
{
    /// <summary>
    /// Which of the headset's own pictures is drawn in which frame (T-308): in play the board above the left hand, the message's board, the
    /// thermographic camera's picture of the site and the board that shows it take turns, each once in <see cref="XrBoards.PlayFrames"/> frames, so
    /// the two dear ones never fall into one frame. News on a board is drawn at once: if the camera's picture was due then, it comes one frame
    /// later. Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public sealed class XrTurns
    {
        private const int HandTurn = 0, MessageTurn = 1, CameraTurn = 2;

        private int _frame;
        private bool _late, _drew;

        /// <summary>The left hand's board is drawn in this frame.</summary>
        public bool Hand { get; private set; }

        /// <summary>The board with the message and the prompt is drawn in this frame.</summary>
        public bool Message { get; private set; }

        /// <summary>The board with the camera's picture is drawn in this frame: right after the picture.</summary>
        public bool Finder { get; private set; }

        /// <summary>The camera's picture was due in this frame, but news on the left hand's board goes first.</summary>
        public bool CameraWaits { get; private set; }

        /// <summary>The camera's picture is due in the next frame.</summary>
        public bool CameraNext { get; private set; }

        /// <summary>
        /// Goes on by one frame. <paramref name="handNews"/>, <paramref name="messageNews"/>: a warning or message is new on that board;
        /// <paramref name="moving"/>: the left hand's board fades just now and is drawn whenever it can; <paramref name="camera"/>: the camera is in the hand.
        /// </summary>
        public void Tick(bool handNews, bool messageNews, bool moving, bool camera)
        {
            var due = CameraNext && camera;
            var waited = CameraWaits;
            _frame = (_frame + 1) % XrBoards.PlayFrames;
            handNews |= _late;
            Hand = !(due && waited) && (handNews || _frame == HandTurn || moving && !due); // the camera waits one frame, never two
            _late = handNews && !Hand;
            CameraWaits = due && Hand;
            Finder = _drew;
            _drew = due && !CameraWaits;
            Message = messageNews || _frame == MessageTurn;
            CameraNext = CameraWaits || _frame + 1 == CameraTurn;
        }
    }
}
