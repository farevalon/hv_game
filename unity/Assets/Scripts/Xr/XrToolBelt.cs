#nullable enable

using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The carried tools as pictures to point at, for the headset's left hand (T-550), version 3's <c>ToolBelt</c>: the desktop has the keys 1-9 for them. The tool in hand
    /// has the frame and a mark. Bottom right of its parent; it takes no input itself (<see cref="SlotAt"/>).
    /// </summary>
    internal sealed class XrToolBelt : VisualElement
    {
        private const float Picture = 52;

        private readonly Label _hint;
        private readonly VisualElement _slots;
        private readonly List<VisualElement> _boxes = new List<VisualElement>();
        private readonly CarriedWatch _carried = new CarriedWatch();
        private List<string> _tools = new List<string>();
        private int? _aimed;

        /// <summary>The empty belt.</summary>
        public XrToolBelt()
        {
            name = "tool-belt";
            pickingMode = PickingMode.Ignore;
            AddToClassList("dt-panel");
            AddToClassList("dt-belt");
            _hint = Dt.Text("", Dt.Small, "text-muted").In(this, "dt-gap");
            _slots = Dt.Box("dt-flow").In(this);
        }

        /// <summary>Shows the tools of <paramref name="game"/>, with the one in slot <paramref name="aimed"/> (from 1, or null) marked.</summary>
        public void Show(HvGame.Rules.Game game, int? aimed)
        {
            if (!_carried.Changed(game.Equipped, game.Held) && aimed == _aimed)
            {
                return;
            }
            _aimed = aimed;
            var tools = game.ToolSlots.ToList();
            var named = aimed is { } n && n <= tools.Count ? tools[n - 1] : null;
            Dt.Set(_hint, named != null ? game.Items[named].Label : tools.Count > 0 ? HeadsetText.Tools : HeadsetText.NoTools);
            if (!tools.SequenceEqual(_tools))
            {
                _tools = tools;
                _boxes.Clear();
                _slots.Clear();
                foreach (var id in tools)
                {
                    var box = Dt.Box("dt-belt-slot").In(_slots);
                    new PictogramView(Picture).Show(id).In(box);
                    _boxes.Add(box);
                }
            }
            for (var i = 0; i < tools.Count; i++)
            {
                var (held, pointed) = (tools[i] == game.Held, i + 1 == aimed);
                Dt.Fill(_boxes[i], held ? "fill-info" : "field");
                Dt.Edge(_boxes[i], pointed ? "text" : held ? "fill-info" : "edge");
                _boxes[i].EnableInClassList("dt-belt-slot--marked", pointed || held);
            }
        }

        /// <summary>The slot (from 1) at <paramref name="inPicture"/>, or null.</summary>
        public int? SlotAt(Vector2 inPicture)
        {
            var i = _boxes.FindIndex(b => b.worldBound.Contains(inPicture));
            return i < 0 ? (int?)null : i + 1;
        }
    }
}
