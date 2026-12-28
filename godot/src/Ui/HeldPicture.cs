#nullable enable

using Godot;

namespace HvGame.Ui
{
    /// <summary>The picture of the tool in hand for the status panel (T-396); takes no room with an empty hand.</summary>
    public partial class HeldPicture : PictogramView
    {
        /// <summary>A picture of 40 units, in the middle of its line.</summary>
        public HeldPicture() : base(40)
        {
            Name = "HeldPicture";
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
            Visible = false;
        }

        /// <summary>Show the tool with <paramref name="id"/>, or nothing for null.</summary>
        public void ShowTool(string? id)
        {
            Visible = id != null;
            if (id != null)
            {
                Set(id);
            }
        }
    }
}
