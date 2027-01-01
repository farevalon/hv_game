#nullable enable

namespace HvGame.Game
{
    /// <summary>
    /// When the picture of all the headset's panels is drawn, and when the thermographic camera's picture of the site (T-552). Version 3 draws each board by itself
    /// (<see cref="XrTurns"/>); here all boards share one picture (<c>XrPicture</c>). In play both are drawn once in <see cref="XrBoards.PlayFrames"/> frames and
    /// never in the same one: first the camera's, in the next frame the panels, which show it. News on a board is drawn at once, and the camera's picture then
    /// comes one frame later. An open dialog is drawn in every frame, as the pointer moves over it. Pure.
    /// </summary>
    public sealed class XrPictureTurns
    {
        private const int CameraTurn = 2, PanelsTurn = CameraTurn + 1;

        private int _frame;
        private bool _late, _waits;

        /// <summary>The panels are drawn in this frame.</summary>
        public bool Panels { get; private set; }

        /// <summary>The thermographic camera's picture is drawn in this frame.</summary>
        public bool Camera { get; private set; }

        /// <summary>
        /// Goes on by one frame. <paramref name="news"/>: a warning, a message or a board is new; <paramref name="moving"/>: a part fades just now, which is drawn whenever it can;
        /// <paramref name="camera"/>: the camera is in the hand; <paramref name="dialog"/>: a dialog is open.
        /// </summary>
        public void Tick(bool news, bool moving, bool camera, bool dialog)
        {
            _frame = (_frame + 1) % XrBoards.PlayFrames;
            var due = camera && !dialog && (_waits || _frame == CameraTurn);
            news |= _late;
            Panels = dialog || (!(due && _waits) && (news || _frame == PanelsTurn || (moving && !due))); // the camera waits one frame, never two
            _late = news && !Panels;
            _waits = due && Panels;
            Camera = due && !Panels;
        }
    }
}
