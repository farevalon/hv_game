#nullable enable

using Godot;
using HvGame.Ui;

namespace HvGame.Xr
{
    /// <summary>What the player sees in the headset if the game could not load (T-306): there is no run and so no <see cref="XrRig"/>.</summary>
    public partial class XrFailure : Node3D
    {
        private XRCamera3D _camera = null!;
        private XrBoard _board = null!;
        private bool _placed;

        /// <summary>The words shown.</summary>
        public string Text { get; private set; } = "";

        /// <summary>The board with <paramref name="reason"/>, and the tracked head that sees it.</summary>
        public static XrFailure Of(string reason)
        {
            var failure = new XrFailure { Name = "XrFailure", Text = reason };
            var origin = new XROrigin3D { Name = "Origin", Current = true };
            failure.AddChild(origin);
            origin.AddChild(failure._camera = new XRCamera3D { Name = "Head", Current = true, Near = 0.05f });
            failure.AddChild(failure._board = XrBoard.Of("Failure", XrBoards.View, XrBoards.DialogLayer, UiTheme.Create()));
            var column = UiTheme.Column(UiTheme.SpaceM);
            column.AddChild(UiTheme.Bold(UiTheme.Label(HeadsetText.Failed, UiTheme.FontLead, "zone-vicinity")));
            column.AddChild(UiTheme.Label(reason));
            column.AddChild(UiTheme.Label(HeadsetText.FailedHelp));
            var card = new PanelContainer();
            card.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            card.AddThemeStyleboxOverride("panel", UiTheme.Box("panel", 1, UiTheme.SpaceL, "zone-vicinity", 2));
            card.AddChild(column);
            failure._board.Take(card);
            return failure;
        }

        public override void _Process(double delta)
        {
            _board.Show(true, due: true);
            _board.Stand(_camera.GlobalTransform, XrBoards.View.DistanceM, !_placed);
            _placed = _camera.Position != Vector3.Zero; // anew until the head is tracked
        }
    }
}
